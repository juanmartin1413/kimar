using System.Security.Claims;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

public record LineaDeuda(string Descripcion, string Unidad, decimal Cantidad, decimal Precio);
public record PagoAnterior(DateOnly Fecha, decimal Monto, string FormaPago);
public record CargaDeuda(Guid OperacionId, Guid ClienteId, DateOnly FechaOperacion, DateOnly Vencimiento,
    decimal Total, List<LineaDeuda> Items, List<PagoAnterior> Historicos, string? Observaciones = null,
    string? Remito = null, string? Factura = null, string? Emisor = null, string? Motivo = null,
    Guid? FacturaId = null, Guid? Id = null, Guid? RevisionId = null, bool ConfirmarCoincidencia = false);
public record DatosGrupo(string Nombre, List<Guid> Clientes, Guid? Id = null);

[ApiController, Route("api/cobranzas"), Authorize(Roles = Roles.Gestion)]
public class DeudasController(KimarDbContext db) : ControllerBase
{
    private Guid Usuario => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private Task Bloquear() => db.Database.ExecuteSqlRawAsync("LOCK TABLE \"Cobranzas\" IN SHARE ROW EXCLUSIVE MODE");

    [HttpGet("grupos")]
    public async Task<IActionResult> Grupos()
    {
        var grupos = await db.GruposCobranza.OrderBy(g => g.Nombre).Select(g => new {
            g.Id, g.Nombre, clientes = g.Miembros.Where(m => m.Hasta == null).Select(m => m.ClienteId).ToList(),
            saldoAFavor = db.PagosCliente.Where(p => p.AnuladoEn == null && p.GrupoId == g.Id).Sum(p => p.Monto - p.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto)),
            pendienteRecepcion = db.RecepcionesPago.Where(r => r.GrupoId == g.Id && r.Estado == "pendiente").Sum(r => r.Monto)
        }).ToListAsync();
        return Ok(grupos);
    }

    [HttpPost("grupos")]
    public async Task<IActionResult> GuardarGrupo(DatosGrupo req)
    {
        var nombre = req.Nombre.Trim();
        if (nombre.Length is 0 or > 150 || req.Clientes.Count == 0 || req.Clientes.Distinct().Count() != req.Clientes.Count)
            return BadRequest(new { error = "Ingresá el nombre y los locales del grupo." });
        await using var tx = await db.Database.BeginTransactionAsync();
        await Bloquear();
        var grupo = req.Id == null ? new GrupoCobranza() : await db.GruposCobranza.Include(g => g.Miembros).SingleOrDefaultAsync(g => g.Id == req.Id);
        if (grupo == null) return NotFound();
        if (await db.GruposCobranza.AnyAsync(g => g.Id != grupo.Id && g.Nombre.ToLower() == nombre.ToLower()) ||
            await db.MiembrosCobranza.AnyAsync(m => m.GrupoCobranzaId != grupo.Id && m.Hasta == null && req.Clientes.Contains(m.ClienteId)))
            return Conflict(new { error = "Nombre ocupado o cliente perteneciente a otro grupo." });
        if (await db.Clientes.CountAsync(c => req.Clientes.Contains(c.Id)) != req.Clientes.Count) return BadRequest();
        if (req.Id == null) db.GruposCobranza.Add(grupo);
        grupo.Nombre = nombre;
        var actuales = grupo.Miembros.Where(m => m.Hasta == null).ToList();
        foreach (var m in actuales.Where(m => !req.Clientes.Contains(m.ClienteId))) m.Hasta = DateTime.UtcNow;
        foreach (var id in req.Clientes.Except(actuales.Select(m => m.ClienteId)))
            db.MiembrosCobranza.Add(new() { GrupoCobranzaId = grupo.Id, ClienteId = id, UsuarioId = Usuario });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { grupo.Id });
    }

    [HttpGet("factura/{id:guid}")]
    public async Task<IActionResult> Factura(Guid id)
    {
        var f = await db.ComprobantesFiscales.Include(x => x.RenglonesLibres)
            .SingleOrDefaultAsync(x => x.Id == id && x.Origen == "libre" && x.Tipo == 1 && x.Estado == "autorizado" && x.Ambiente == "production");
        if (f == null) return NotFound();
        return Ok(new { f.ClienteId, f.ReceptorRazonSocial, f.Total, f.Fecha, numero = $"{f.PuntoVenta:D5}-{f.Numero:D8}",
            deudaId = await db.Cobranzas.Where(c => c.FacturaLibreId == id).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(),
            anulada = await db.ComprobantesFiscales.AnyAsync(n => n.ComprobanteOrigenId == id && n.Estado == "autorizado"),
            items = Lineas(f) });
    }

    private static List<LineaDeuda> Lineas(ComprobanteFiscal f) => f.RenglonesLibres.OrderBy(i => i.Orden)
        .Select(i => new LineaDeuda(i.Descripcion, i.Unidad, i.Cantidad, i.Precio)).ToList();

    public static decimal Validar(CargaDeuda d)
    {
        if (d.OperacionId == Guid.Empty || d.FechaOperacion == default || d.FechaOperacion > ComisionService.Hoy ||
            d.Vencimiento < d.FechaOperacion || d.Total <= 0 || d.Total > 9999999999999999.99m || d.Total != FiscalRules.Money(d.Total) ||
            d.Observaciones?.Length > 500 || d.Items.Any(i => string.IsNullOrWhiteSpace(i.Descripcion) || i.Cantidad <= 0 || i.Precio < 0 || i.Cantidad > 1e12m || i.Precio > 1e15m))
            throw new FiscalException("Revisá las fechas, el importe, las observaciones y los productos.");
        if (d.FacturaId == null && d.Items.Count > 0 && d.Items.Sum(i => FiscalRules.Money(i.Cantidad * i.Precio)) != d.Total && string.IsNullOrWhiteSpace(d.Motivo))
            throw new FiscalException("Explicá la diferencia entre los productos y el total.");
        if (d.Historicos.Any(h => h.Monto <= 0 || h.Monto > d.Total || FiscalRules.Money(h.Monto) != h.Monto ||
            h.Fecha == default || h.Fecha > ComisionService.Hoy || h.FormaPago is not ("efectivo" or "transferencia" or "cheque")) ||
            d.Historicos.Sum(h => h.Monto) > d.Total)
            throw new FiscalException("Revisá los pagos históricos. No pueden superar el total.");
        return d.Historicos.Sum(h => h.Monto);
    }

    [HttpPost("deudas")]
    public async Task<IActionResult> Guardar(CargaDeuda req)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await Bloquear();
        var datos = FiscalRules.Serialize(req);
        var previa = await db.RevisionesDeuda.FindAsync(req.OperacionId);
        if (previa != null) return previa.UsuarioId == Usuario && previa.Datos == datos
            ? Ok(new { id = previa.CobranzaId }) : Conflict(new { error = "Operación ya registrada con otros datos." });
        var c = req.Id == null ? new Cobranza() : await db.Cobranzas.Include(x => x.Imputaciones).SingleOrDefaultAsync(x => x.Id == req.Id);
        if (c == null) return NotFound();
        if (req.Id != null && (c.VentaId != null || c.FacturaLibreId != null || c.Estado == "cancelado" ||
            c.RevisionId == null || c.RevisionId != req.RevisionId || c.ClienteId != req.ClienteId))
            return Conflict(new { error = "La deuda cambió o no admite edición." });
        if (!await db.Clientes.AnyAsync(x => x.Id == req.ClienteId && (x.Activo || req.Id != null)))
            return BadRequest(new { error = "Elegí un cliente activo." });
        if (req.FacturaId.HasValue)
        {
            var f = await db.ComprobantesFiscales.Include(x => x.RenglonesLibres).SingleOrDefaultAsync(x => x.Id == req.FacturaId);
            if (f == null || f.Origen != "libre" || f.Tipo != 1 || f.Ambiente != "production" || f.Estado != "autorizado" ||
                f.ClienteId != null && f.ClienteId != req.ClienteId || f.Total != req.Total ||
                await db.ComprobantesFiscales.AnyAsync(n => n.ComprobanteOrigenId == f.Id && n.Estado == "autorizado") ||
                await db.Cobranzas.AnyAsync(x => x.FacturaLibreId == f.Id))
                return Conflict(new { error = "Revisá vigencia, cliente, total y vínculo de la factura." });
            if (req.Id != null)
            {
                if (c.Monto != f.Total) return BadRequest(new { error = "El importe de la deuda no coincide con la factura." });
                req = FiscalRules.Deserialize<CargaDeuda>(c.DetalleExterno!) with { FacturaId = f.Id, OperacionId = req.OperacionId };
            }
            else req = req with { FechaOperacion = f.Fecha, Items = Lineas(f) };
        }
        else if (req.Id != null && (c.Imputaciones.Count > 0 || string.IsNullOrWhiteSpace(req.Motivo)))
            return Conflict(new { error = "La corrección requiere un motivo y no admite cobros posteriores." });
        var historico = Validar(req);
        if (!req.ConfirmarCoincidencia && req.Id == null && await db.Cobranzas.AnyAsync(x => x.ClienteId == req.ClienteId &&
            x.Estado != "cancelado" && ((x.FechaOperacion ?? x.Venta!.FechaEntrega) == req.FechaOperacion && x.Monto == req.Total ||
            req.Remito != null && x.RemitoExterno == req.Remito || req.Factura != null && x.FacturaExterna == req.Factura)))
            return Conflict(new { error = "Posible duplicado. Revisá las deudas del cliente antes de confirmar." });
        if (req.Id == null) db.Cobranzas.Add(c);
        var registro = FiscalRules.Serialize(req);
        c.ClienteId = req.ClienteId;
        c.Fecha = req.Vencimiento;
        c.FechaOperacion = req.FechaOperacion;
        c.FacturaLibreId = req.FacturaId;
        c.Monto = req.Total;
        c.RemitoExterno = req.Remito;
        c.FacturaExterna = req.Factura;
        c.Observaciones = req.Observaciones;
        c.PagadoHistorico = historico;
        c.DetalleExterno = registro;
        c.RevisionId = req.OperacionId;
        db.RevisionesDeuda.Add(new() { Id = req.OperacionId, UsuarioId = Usuario, Cobranza = c, Datos = datos });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { c.Id });
    }
}
