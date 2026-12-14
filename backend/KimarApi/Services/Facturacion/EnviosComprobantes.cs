using System.Net.Mail;
using KimarApi.Data;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services.Facturacion;

public record SolicitarEnvio(Guid SolicitudId, string Email, Guid? Confirmado);
public class EnvioOcupado(string message) : Exception(message);

public class EnviosComprobantes(KimarDbContext db, FiscalConfig fiscal, ICorreoFiscal correo, TimeProvider reloj,
    ILogger<EnviosComprobantes> logger)
{
    DateTime Ahora => reloj.GetUtcNow().UtcDateTime;
    FiscalLock Cerrojo(Guid id) => new(db, FiscalRules.LockKey("email:" + id));
    IQueryable<EnvioComprobante> Historial(Guid id) => db.EnviosComprobantes.Where(e => e.ComprobanteFiscalId == id);
    // Con el cerrojo adquirido, un envío todavía en curso pertenece a un proceso interrumpido.
    async Task RecuperarInterrupcion(Guid id, CancellationToken ct)
    {
        var interrumpidos = await Historial(id).Where(e => e.Estado == "en_curso" || e.Estado == "pausado").ToListAsync(ct);
        foreach (var e in interrumpidos) e.Estado = e.Estado == "en_curso" ? "sin_confirmar" : "cancelado";
        if (interrumpidos.Count > 0) await db.SaveChangesAsync(ct);
    }
    public static bool DireccionValida(string? email) => email is { Length: > 0 and <= 254 } &&
        !email.Any(char.IsControl) && MailAddress.TryCreate(email, out var address) && address.Address == email && email.Contains('@');

    public async Task<object?> DetalleAsync(Guid id, CancellationToken ct)
    {
        var cliente = await db.ComprobantesFiscales.Where(c => c.Id == id).Select(c => new {
            PdfDisponible = c.Estado == "autorizado" && c.RutaPdf != null,
            Email = db.Clientes.Where(x => x.Id == (c.VentaId != null ? c.Venta!.ClienteId : c.ClienteId)).Select(x => x.Email).FirstOrDefault()
        }).SingleOrDefaultAsync(ct);
        if (cliente == null) return null;
        var historial = await Historial(id).OrderByDescending(e => e.Procesado ?? e.Programado).ThenByDescending(e => e.Id)
            .Select(e => new { e.Id, e.Email, e.Estado, e.IntentoAutomatico, e.Programado, e.Procesado }).ToListAsync(ct);
        return new { cliente.Email, cliente.PdfDisponible, historial };
    }

    public async Task SolicitarAsync(Guid id, SolicitarEnvio req, Guid usuario, CancellationToken ct)
    {
        var email = req.Email?.Trim();
        if (!DireccionValida(email) || req.SolicitudId == Guid.Empty) throw new FiscalException("Ingresá una dirección de email válida.");
        await using var gate = Cerrojo(id);
        if (!await gate.TryAcquireAsync(ct)) throw new EnvioOcupado("Hay un envío en curso. Volvé a consultar en unos segundos.");
        await RecuperarInterrupcion(id, ct);
        var c = await db.ComprobantesFiscales.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (c?.Estado != "autorizado" || c.RutaPdf == null || !File.Exists(Path.Combine(fiscal.StorageRoot, c.RutaPdf)))
            throw new FiscalException("El PDF autorizado todavía no está disponible.");
        var anterior = await db.EnviosComprobantes.FindAsync([req.SolicitudId], ct);
        if (anterior != null)
        {
            if (anterior.ComprobanteFiscalId == id && anterior.Email == email && anterior.UsuarioId == usuario) return;
            throw new EnvioOcupado("La solicitud de envío ya fue utilizada.");
        }
        var ultimo = await Historial(id).Where(e => e.Estado == "enviado" || e.Estado == "sin_confirmar")
            .OrderByDescending(e => e.Procesado).ThenByDescending(e => e.Id).FirstOrDefaultAsync(ct);
        if (ultimo?.Id != req.Confirmado) throw new EnvioOcupado("El estado del envío cambió. Revisá el destinatario y confirmá la copia.");
        if (await Historial(id).AnyAsync(e => e.Estado == "pendiente" && e.IntentoAutomatico == null, ct))
            throw new EnvioOcupado("Ya hay un envío manual pendiente.");
        db.EnviosComprobantes.Add(new() { Id = req.SolicitudId, ComprobanteFiscalId = id, Email = email,
            Programado = Ahora, UsuarioId = usuario, CopiaDe = ultimo?.Id });
        await db.SaveChangesAsync(ct);
    }

    public async Task ProcesarAsync(Guid id, CancellationToken ct)
    {
        await using var gate = Cerrojo(id);
        if (!await gate.TryAcquireAsync(ct)) return;
        await RecuperarInterrupcion(id, ct);
        var pendientes = await Historial(id).Where(e => e.Estado == "pendiente")
            .OrderBy(e => e.IntentoAutomatico != null).ThenBy(e => e.Programado).ToListAsync(ct);
        var actual = pendientes.FirstOrDefault();
        if (actual == null || actual.Programado > Ahora) return;
        var c = await db.ComprobantesFiscales.Include(c => c.Venta).SingleAsync(c => c.Id == id, ct);
        if (c.RutaPdf == null) return;
        var automatico = pendientes.FirstOrDefault(e => e != actual && e.IntentoAutomatico != null);
        bool transmitiendo = false;
        bool aceptado = false;
        try
        {
            if (DireccionValida(actual.Email))
            {
                var pdf = await File.ReadAllBytesAsync(Path.Combine(fiscal.StorageRoot, c.RutaPdf), ct);
                var original = c.ComprobanteOrigenId.HasValue ? await db.ComprobantesFiscales.FindAsync([c.ComprobanteOrigenId], ct) : null;
                aceptado = await correo.EnviarAsync(Mensaje(c, original, actual, pdf), async () =>
                {
                    // Persistir antes del POST final. Una caída del proceso aquí requiere revisión humana.
                    actual.Estado = "en_curso";
                    actual.Procesado = Ahora;
                    if (automatico != null) automatico.Estado = "pausado";
                    await db.SaveChangesAsync(ct);
                    transmitiendo = true;
                }, ct);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Error de correo en solicitud {Id} ({Tipo})", actual.Id, ex.GetType().Name);
            if (transmitiendo)
            {
                await RecuperarInterrupcion(id, ct);
                return;
            }
        }
        ct.ThrowIfCancellationRequested();
        actual.Estado = aceptado ? "enviado" : "fallido";
        actual.Procesado = Ahora;
        if (aceptado && automatico != null) automatico.Estado = "cancelado";
        if (!aceptado)
        {
            if (automatico != null) automatico.Estado = "pendiente";
            if (actual.IntentoAutomatico is int intento && intento < 4)
                db.EnviosComprobantes.Add(new() { ComprobanteFiscalId = id, Email = actual.Email,
                    IntentoAutomatico = intento + 1, Programado = Ahora.AddHours(1) });
        }
        await db.SaveChangesAsync(ct);
    }

    static CorreoFiscal Mensaje(ComprobanteFiscal c, ComprobanteFiscal? original, EnvioComprobante envio, byte[] pdf)
    {
        string numero = $"{c.PuntoVenta:D5}-{c.Numero:D8}";
        string tipo = c.Tipo == 3 ? "nota de crédito" : "factura";
        string detalle = envio.CopiaDe.HasValue ? $"Te compartimos una copia de la {tipo} {numero}" : $"Te enviamos adjunta la {tipo} {numero}";
        if (original != null) detalle += $", correspondiente a la factura {original.PuntoVenta:D5}-{original.Numero:D8}";
        else if (!envio.CopiaDe.HasValue) detalle += c.Venta != null
            ? $" por tu compra del {DateOnly.FromDateTime(c.Venta.FechaCreacion.AddHours(-3)):dd/MM/yyyy}"
            : $", emitida el {c.Fecha:dd/MM/yyyy}";
        var remito = c.Venta?.NroRemito?.Trim();
        if (!string.IsNullOrEmpty(remito)) detalle += $". El remito de esta venta es el N.º {remito}";
        var texto = $"Hola, ¿cómo estás?\n\n{detalle}.\n\nSi tenés alguna consulta o necesitás que revisemos algún dato, podés responder a este correo. Con gusto te ayudamos.\n\n¡Gracias por tu compra!\nEl equipo de Kimar";
        return new(envio.Email!, $"Tu {tipo} {numero} | Kimar", texto, $"{(c.Tipo == 3 ? "NC" : "FC")}-A-{numero}.pdf", pdf);
    }
}

public class CorreoFiscalWorker(IServiceScopeFactory scopes, ILogger<CorreoFiscalWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        do
        {
            try
            {
                using var lookup = scopes.CreateScope();
                var db = lookup.ServiceProvider.GetRequiredService<KimarDbContext>();
                var ids = await db.EnviosComprobantes.Where(e => (e.Estado == "en_curso" || e.Estado == "pendiente") && e.Programado <= DateTime.UtcNow &&
                    e.ComprobanteFiscal.RutaPdf != null).OrderBy(e => e.Programado).Select(e => e.ComprobanteFiscalId).Take(100).ToListAsync(ct);
                foreach (var id in ids.Distinct())
                {
                    using var scope = scopes.CreateScope();
                    try { await scope.ServiceProvider.GetRequiredService<EnviosComprobantes>().ProcesarAsync(id, ct); }
                    catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogError(ex, "Error procesando correo {Id}", id); }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogError(ex, "Error consultando correos pendientes"); }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
