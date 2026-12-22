using KimarApi.Data;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services.Facturacion;

public class FiscalProcessor(KimarDbContext db, IArcaClient arca, FiscalConfig config, FiscalPdf pdf, ILogger<FiscalProcessor> logger,
    IConfiguration? settings = null)
{
    public async Task ProcessAsync(Guid id, CancellationToken ct)
    {
        var c = await db.ComprobantesFiscales.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (c is null || c.Estado == "borrador" || (c.VentaId is null && !(c.Origen == "libre" && c.ConfirmadoEn != null))) return;
        await using var gate = new FiscalLock(db, FiscalRules.LockKey($"{c.Ambiente}:{c.CuitEmisor}:{c.PuntoVenta}:{c.Tipo}"));
        if (!await gate.TryAcquireAsync(ct)) return;
        await using var saleGate = new FiscalLock(db, FiscalRules.LockKey("editar-venta:" + (c.VentaId ?? c.Id)));
        if (!await saleGate.TryAcquireAsync(ct)) return;
        await db.Entry(c).ReloadAsync(ct);
        if (c.Estado == "autorizado") { await SavePdfAsync(c, ct); return; }
        if (c.ProximoIntento is null || c.ProximoIntento > DateTime.UtcNow) return;
        // No avanzar una serie si hay un número cuyo resultado todavía no conocemos.
        if (await db.ComprobantesFiscales.AnyAsync(o => o.Id != c.Id && o.Ambiente == c.Ambiente &&
            o.CuitEmisor == c.CuitEmisor && o.PuntoVenta == c.PuntoVenta && o.Tipo == c.Tipo && o.Numero != null && o.Cae == null, ct))
        {
            c.UltimoError = "La serie tiene una emisión pendiente de conciliación. Se reintentará automáticamente.";
            c.ProximoIntento = DateTime.UtcNow.AddMinutes(config.RetryMinutes);
            await db.SaveChangesAsync(ct); return;
        }
        c.Estado = "en_proceso"; c.Intentos++; c.UltimoIntento = DateTime.UtcNow;
        c.ProximoIntento = DateTime.UtcNow.AddMinutes(config.RetryMinutes);
        await db.SaveChangesAsync(ct); // durable antes de cualquier llamada; recuperable tras reinicio
        var attempt = new IntentoFiscal { ComprobanteFiscalId = c.Id, Numero = c.Numero, Resultado = "en_proceso" };
        db.IntentosFiscales.Add(attempt); await db.SaveChangesAsync(ct);
        try
        {
            config.Credentials(c.EmisorId, c.Ambiente, c.CuitEmisor, c.PuntoVenta);
            ArcaAuthorization? authorization = null;
            if (c.Numero.HasValue)
            {
                authorization = await arca.ConsultarAsync(c, ct);
                if (authorization is null && await arca.UltimoAsync(c, ct) >= c.Numero)
                    throw new FiscalException("La numeración avanzó sin poder recuperar este comprobante. Requiere conciliación.");
                if (authorization is null && c.Tipo == 1 && await db.Ventas.AnyAsync(v => v.Id == c.VentaId && v.AnuladaEn != null, ct))
                {
                    c.Numero = null; c.Estado = attempt.Resultado = "cancelado"; c.ProximoIntento = null;
                    await db.SaveChangesAsync(ct); return;
                }
                if (authorization is null && await RequiereCorreccionTrasConsultaAsync(c, ct))
                    throw new ArcaRejectedException("ARCA confirmó que el número reservado no está autorizado. Revisá la fecha y los datos en «Corregir y confirmar».");
            }
            if (authorization is null)
            {
                try {
                    var datos = FiscalRules.Deserialize<KimarApi.Models.DTOs.DatosFiscales>(c.DatosJson);
                    FiscalRules.ValidateDate(c.Fecha, datos.Emision?.Concepto ?? 1);
                    FiscalRules.ValidateEmision(datos.Emision, c.Fecha, c.Tipo);
                }
                catch (FiscalException) { c.Numero = null; throw; } // consulta previa descartó autorización
                if (c.Numero is null)
                {
                    c.Numero = await arca.UltimoAsync(c, ct) + 1;
                    attempt.Numero = c.Numero;
                    await db.SaveChangesAsync(ct); // reservar el número antes de emitir
                }
                var original = c.ComprobanteOrigenId.HasValue ? await db.ComprobantesFiscales.FindAsync([c.ComprobanteOrigenId.Value], ct) : null;
                authorization = await arca.EmitirAsync(c, original, ct);
            }
            // Autorización y efecto comercial se confirman juntos; nunca duplicar el ajuste al recuperar.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (c.VentaId.HasValue)
            {
                var moneyKey = FiscalRules.LockKey("cobranza:" + c.VentaId);
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({moneyKey})", ct);
            }
            c.Cae = authorization.Cae; c.VencimientoCae = authorization.Vencimiento;
            c.ObservacionesArca = authorization.Observaciones; c.Estado = "autorizado";
            c.AutorizadoEn = DateTime.UtcNow; c.ProximoIntento = null; c.UltimoError = null;
            if (c.VentaId.HasValue)
            {
                var venta = await db.Ventas.Include(v => v.Anulacion).Include(v => v.Cobranzas).ThenInclude(x => x.Imputaciones).FirstAsync(v => v.Id == c.VentaId, ct);
                if (c.Tipo == 1 && venta.Anulacion is { } a)
                    db.ComprobantesFiscales.Add(FacturacionService.NuevaNc(c, new(a.Motivo, "anular_venta"), a.UsuarioId));
                if (venta.AnuladaEn == null && c.Tipo == 1 && c.Origen == "venta" && c.Ambiente == "production" && settings?.GetValue<bool>("ZohoMail:Automatico") == true)
                {
                    var email = await db.Clientes.Where(x => x.Id == venta.ClienteId).Select(x => x.Email).SingleAsync(ct);
                    db.EnviosComprobantes.Add(new() { ComprobanteFiscalId = c.Id, Email = email?.Trim(), IntentoAutomatico = 1,
                        Estado = string.IsNullOrWhiteSpace(email) ? "sin_email" : "pendiente" });
                }
                if (c.Tipo == 1) venta.NroFactura = $"{c.PuntoVenta:D5}-{c.Numero:D8}";
                if (c.Tipo == 3 && c.EfectoComercial == "anular_venta" && venta.AnuladaEn == null)
                {
                    // Solicitudes anteriores al circuito integral que todavía estaban en cola.
                    AnulacionService.Invalidar(venta, DateTime.UtcNow);
                    var cobrado = venta.Cobranzas.SelectMany(x => x.Imputaciones).Where(i => i.RevertidaEn == null).Sum(i => i.Monto);
                    db.AnulacionesVenta.Add(new() { VentaId = venta.Id, OperacionId = c.Id, UsuarioId = c.UsuarioId,
                        Responsable = await db.Usuarios.Where(u => u.Id == c.UsuarioId).Select(u => u.Nombre).FirstOrDefaultAsync(ct) ?? "Histórico",
                        Motivo = c.Motivo ?? "NC anterior", Observaciones = "Revisar devolución física", FechaHecho = c.Fecha,
                        Liberado = cobrado, DeudaCancelada = Math.Max(0, venta.Total - cobrado) });
                }
            }
            await Cuentas.ActualizarFactura(db, c, ct);
            attempt.Resultado = "autorizado"; attempt.Detalle = authorization.Observaciones;
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch (ArcaRejectedException ex)
        {
            c.Estado = "rechazado"; c.Numero = null; c.ProximoIntento = null; c.UltimoError = ex.Message;
            attempt.Resultado = c.Estado; attempt.Detalle = ex.Message; await db.SaveChangesAsync(ct);
        }
        catch (FiscalException ex)
        {
            c.Estado = "requiere_atencion"; c.ProximoIntento = null; c.UltimoError = ex.Message;
            attempt.Resultado = c.Estado; attempt.Detalle = ex.Message; await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is ArcaTransientException or HttpRequestException or TaskCanceledException or System.Xml.XmlException)
        {
            c.Estado = c.Numero.HasValue ? "desconocido" : "pendiente";
            c.UltimoError = ex is ArcaTransientException ? ex.Message : "Error de comunicación con ARCA. Se verificará la emisión y se reintentará automáticamente.";
            attempt.Resultado = ex is ArcaSecuenciaException ? "arca_10016" : c.Estado;
            attempt.Detalle = c.UltimoError;
            await db.SaveChangesAsync(CancellationToken.None);
        }
        // Los errores de persistencia no se convierten en rechazos: queda en_proceso y se concilia.
        if (c.Estado == "autorizado") await SavePdfAsync(c, ct);
    }
    private async Task<bool> RequiereCorreccionTrasConsultaAsync(ComprobanteFiscal c, CancellationToken ct)
    {
        // Una corrección puede volver a reservar el mismo número. Solo cuenta su ciclo actual.
        var historial = db.IntentosFiscales.Where(i => i.ComprobanteFiscalId == c.Id);
        var correccion = await historial.Where(i => i.Resultado == "correccion")
            .MaxAsync(i => (DateTime?)i.Fecha, ct);
        return await historial.Where(i => i.Numero == c.Numero && (correccion == null || i.Fecha > correccion))
            .AnyAsync(i => i.Resultado == "verificacion_manual" || i.Resultado == "arca_10016" ||
                // Compatibilidad con intentos guardados antes de identificar el 10016 por código.
                (i.Resultado == "desconocido" && i.Detalle != null &&
                 (i.Detalle.StartsWith("Resultado de ARCA pendiente de conciliación: 10016:") ||
                  i.Detalle.Contains("; 10016:"))), ct);
    }

    private async Task SavePdfAsync(ComprobanteFiscal c, CancellationToken ct)
    {
        if (c.RutaPdf is not null && File.Exists(Path.Combine(config.StorageRoot, c.RutaPdf))) return;
        try
        {
            var original = c.ComprobanteOrigenId.HasValue ? await db.ComprobantesFiscales.FindAsync([c.ComprobanteOrigenId.Value], ct) : null;
            var file = await pdf.SaveAsync(c, original, ct);
            c.RutaPdf = file.Path; c.HashPdf = file.Hash; c.ErrorPdf = null;
            c.ProximoIntento = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error generando PDF fiscal {Id}", c.Id);
            c.ErrorPdf = "El comprobante está autorizado. La generación del PDF se reintentará automáticamente.";
            c.ProximoIntento = DateTime.UtcNow.AddMinutes(config.RetryMinutes);
        }
        await db.SaveChangesAsync(ct);
    }
}

public class FiscalWorker(IServiceScopeFactory scopes, ILogger<FiscalWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                List<Guid> ids;
                using (var scope = scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<KimarDbContext>();
                    ids = await db.ComprobantesFiscales.AsNoTracking().Where(c => (c.VentaId != null || c.Origen == "libre" && c.ConfirmadoEn != null) &&
                        (c.ProximoIntento <= DateTime.UtcNow || c.Estado == "autorizado" && c.RutaPdf == null && c.ProximoIntento == null))
                        .OrderBy(c => c.FechaCreacion).Select(c => c.Id).Take(100).ToListAsync(stoppingToken);
                }
                foreach (var id in ids)
                {
                    using var scope = scopes.CreateScope();
                    try { await scope.ServiceProvider.GetRequiredService<FiscalProcessor>().ProcessAsync(id, stoppingToken); }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogError(ex, "No se pudo procesar solicitud fiscal {Id}", id); }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogError(ex, "Error consultando pendientes fiscales"); }
            if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
        }
    }
}
