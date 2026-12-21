using KimarApi.Data;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services.Facturacion;

public record SolicitarEnvio(Guid SolicitudId, string Email, Guid? Confirmado, bool IncluirCbu = true);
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

    public async Task<object?> DetalleAsync(Guid id, CancellationToken ct)
    {
        var cliente = await db.ComprobantesFiscales.Where(c => c.Id == id).Select(c => new {
            PdfDisponible = c.Estado == "autorizado" && c.RutaPdf != null,
            PermiteCbu = c.Tipo == 1 && c.CuitEmisor == "30719717485",
            Email = db.Clientes.Where(x => x.Id == (c.VentaId != null ? c.Venta!.ClienteId : c.ClienteId)).Select(x => x.Email).FirstOrDefault()
        }).SingleOrDefaultAsync(ct);
        if (cliente == null) return null;
        var historial = await Historial(id).OrderByDescending(e => e.Procesado ?? e.Programado).ThenByDescending(e => e.Id)
            .Select(e => new { e.Id, e.Email, e.Estado, e.IntentoAutomatico, e.Programado, e.Procesado }).ToListAsync(ct);
        return new { cliente.Email, cliente.PdfDisponible, cliente.PermiteCbu, historial };
    }

    public async Task SolicitarAsync(Guid id, SolicitarEnvio req, Guid usuario, CancellationToken ct)
    {
        var email = Destinatarios.Normalizar(req.Email);
        if (email == null || req.SolicitudId == Guid.Empty) throw new FiscalException("Ingresá direcciones de correo válidas, separadas por comas.");
        await using var gate = Cerrojo(id);
        if (!await gate.TryAcquireAsync(ct)) throw new EnvioOcupado("Hay un envío en curso. Volvé a consultar en unos segundos.");
        await RecuperarInterrupcion(id, ct);
        var c = await db.ComprobantesFiscales.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (c?.Estado != "autorizado" || c.RutaPdf == null || !File.Exists(Path.Combine(fiscal.StorageRoot, c.RutaPdf)))
            throw new FiscalException("El PDF autorizado todavía no está disponible.");
        var anterior = await db.EnviosComprobantes.FindAsync([req.SolicitudId], ct);
        if (anterior != null)
        {
            if (anterior.ComprobanteFiscalId == id && anterior.Email == email && anterior.UsuarioId == usuario
                && anterior.OmitirCbu == !req.IncluirCbu) return;
            throw new EnvioOcupado("La solicitud de envío ya fue utilizada.");
        }
        var ultimo = await Historial(id).Where(e => e.Estado == "enviado" || e.Estado == "sin_confirmar")
            .OrderByDescending(e => e.Procesado).ThenByDescending(e => e.Id).FirstOrDefaultAsync(ct);
        if (ultimo?.Id != req.Confirmado) throw new EnvioOcupado("El estado del envío cambió. Revisá el destinatario y confirmá la copia.");
        if (await Historial(id).AnyAsync(e => e.Estado == "pendiente" && e.IntentoAutomatico == null, ct))
            throw new EnvioOcupado("Ya hay un envío manual pendiente.");
        db.EnviosComprobantes.Add(new() { Id = req.SolicitudId, ComprobanteFiscalId = id, Email = email,
            Programado = Ahora, UsuarioId = usuario, CopiaDe = ultimo?.Id, OmitirCbu = !req.IncluirCbu });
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
        var c = await db.ComprobantesFiscales
            .Include(c => c.Venta!).ThenInclude(v => v.Cliente)
            .Include(c => c.Venta!).ThenInclude(v => v.Vendedor)
            .Include(c => c.Venta!).ThenInclude(v => v.Items)
            .SingleAsync(c => c.Id == id, ct);
        if (c.Tipo == 1 && c.Venta?.AnuladaEn != null)
        {
            foreach (var envio in pendientes.Where(e => e.IntentoAutomatico != null))
            {
                envio.Estado = "cancelado";
                envio.Procesado = Ahora;
            }
            await db.SaveChangesAsync(ct);
            if (actual.IntentoAutomatico != null) return;
            pendientes.RemoveAll(e => e.IntentoAutomatico != null);
        }
        if (c.RutaPdf == null) return;
        var automatico = pendientes.FirstOrDefault(e => e != actual && e.IntentoAutomatico != null);
        bool transmitiendo = false;
        bool aceptado = false;
        try
        {
            if (Destinatarios.Normalizar(actual.Email) is string destinatarios)
            {
                actual.Email = destinatarios;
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

    static readonly Lazy<AdjuntoCorreo> DatosBancarios = new(() =>
    {
        using var imagen = typeof(EnviosComprobantes).Assembly.GetManifestResourceStream("DatosBancariosTesorosMarinos")
            ?? throw new FileNotFoundException("Falta el adjunto de datos bancarios de Tesoros Marinos.");
        var bytes = new byte[imagen.Length];
        imagen.ReadExactly(bytes);
        return new AdjuntoCorreo("Datos bancarios - Tesoros Marinos.png", bytes, "image/png");
    });

    static CorreoFiscal Mensaje(ComprobanteFiscal c, ComprobanteFiscal? original, EnvioComprobante envio, byte[] pdf)
    {
        string numero = $"{c.PuntoVenta:D5}-{c.Numero:D8}";
        string tipo = c.Tipo == 3 ? "nota de crédito" : "factura";
        string apertura = envio.CopiaDe.HasValue ? "Le enviamos una copia de la" : "Le enviamos adjunta la";
        var fecha = c.Venta != null ? DateOnly.FromDateTime(c.Venta.FechaCreacion.AddHours(-3)) : c.Fecha;
        var fechaLarga = fecha.ToString("d 'de' MMMM 'de' yyyy", System.Globalization.CultureInfo.GetCultureInfo("es-AR"));
        string referenciaFecha = c.Venta != null ? "correspondiente a la venta del" : "emitida el";
        string facturaOriginal = original == null ? "" : $"<p>Factura asociada: N.º {original.PuntoVenta:D5}-{original.Numero:D8}</p>";
        var remito = c.Venta?.NroRemito?.Trim();
        List<AdjuntoCorreo> adjuntos = [new($"{(c.Tipo == 3 ? "NC" : "FC")}-A-{numero}.pdf", pdf)];
        var asunto = $"{(c.Tipo == 3 ? "Nota de crédito" : "Factura")} {numero}";
        string referenciaRemito = "";
        if (!string.IsNullOrEmpty(remito))
        {
            asunto += $" · Remito {remito.ReplaceLineEndings(" ")}";
            referenciaRemito = $"<p><strong>Remito asociado:</strong> N.º {System.Net.WebUtility.HtmlEncode(remito)}</p>";
            if (c.Tipo == 1)
            {
                adjuntos.Add(new($"Remito-{remito.ReplaceLineEndings(" ")}.pdf", RemitoPdf.Render(c.Venta!)));
                referenciaRemito = $"<p>También adjuntamos el remito N.º {System.Net.WebUtility.HtmlEncode(remito)} de esta venta.</p>";
            }
        }
        string transferencia = "";
        if (!envio.OmitirCbu && c.Tipo == 1 && c.CuitEmisor == "30719717485")
        {
            adjuntos.Add(DatosBancarios.Value);
            transferencia = "<p>Para abonar por transferencia, le adjuntamos nuestros nuevos datos bancarios.</p>";
        }
        var html = $"""
            <div lang="es" style="font:16px/1.5 Arial,sans-serif;color:#173238">
              <p>Estimado cliente,</p>
              <p>{apertura} <strong>{tipo} N.º {numero}</strong>, {referenciaFecha} <strong>{fechaLarga}</strong>.</p>
              {referenciaRemito}{facturaOriginal}
              {transferencia}
              <p>Si tiene alguna consulta sobre el comprobante, puede responder a este correo. Nuestro equipo de Administración lo atenderá con gusto.</p>
              <p>Saludos cordiales,<br><strong>Departamento de Administración</strong><br>KIMAR</p>
              <img src="https://kimarcompany.com.ar/kimar-firma-email-v2.png" width="480" style="display:block;width:100%;max-width:480px;height:auto" alt="KIMAR · administracion@kimarcompany.com.ar">
            </div>
            """;
        return new(envio.Email!, asunto + " | KIMAR", html, adjuntos);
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
