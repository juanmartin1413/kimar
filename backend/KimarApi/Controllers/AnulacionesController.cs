using System.Security.Claims;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

[ApiController, Route("api/ventas"), Authorize]
public class AnulacionesController(AnulacionService servicio, KimarDbContext db) : ControllerBase
{
    private Guid UsuarioId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost("{id:guid}/anulacion/preview"), Authorize(Roles = Roles.AnularVenta)]
    public async Task<IActionResult> Preview(Guid id)
    {
        var v = await servicio.Consulta.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        return v == null ? NotFound() : Ok(await servicio.Revisar(v));
    }

    [HttpPost("{id:guid}/anulacion"), Authorize(Roles = Roles.AnularVenta)]
    public async Task<IActionResult> Confirmar(Guid id, SolicitudAnulacion req)
    {
        await servicio.Confirmar(id, req, UsuarioId);
        return await Detalle(id);
    }

    [HttpPost("{id:guid}/anulacion/devoluciones"), Authorize(Roles = Roles.AnularVenta)]
    public async Task<IActionResult> Resolver(Guid id, ResolverDestino req)
    {
        await servicio.Resolver(id, req, UsuarioId);
        return await Detalle(id);
    }

    [HttpGet("{id:guid}/anulacion"), Authorize(Roles = Roles.AnularVenta + ",vendedor,repartidor")]
    public async Task<IActionResult> Detalle(Guid id)
    {
        var q = servicio.Consulta.AsNoTracking().Where(v => v.Id == id && v.Anulacion != null);
        var rol = User.FindFirst("rol")?.Value;
        if (rol == Roles.Vendedor) q = q.Where(v => v.Vendedor.UsuarioId == UsuarioId);
        if (rol == Roles.Repartidor) q = q.Where(v => v.RepartidorId == UsuarioId);
        var v = await q.SingleOrDefaultAsync();
        if (v?.Anulacion is not { } a) return NotFound();
        if (rol == Roles.Repartidor) return Ok(new { v.Id, v.AnuladaEn, v.NroRemito });
        return Ok(new { a.OperacionId, a.Responsable, a.Motivo, a.Observaciones, a.FechaHecho, a.Liberado, a.DeudaCancelada,
            a.NcExterna, v.AnuladaEn, fiscal = AnulacionService.EstadoFiscal(v), historica = a.Huella == "historica",
            comprobantes = v.Comprobantes.Where(c => c.Estado != "borrador").Select(c => new { c.Id, c.Tipo, c.PuntoVenta, c.Numero, c.Estado, c.Total }),
            pagos = v.Cobranzas.SelectMany(c => c.Imputaciones).Select(i => new { i.PagoId, i.Monto, i.RevertidaEn }),
            lineas = AnulacionService.Lineas(v), historial = AnulacionService.Historial(v) });
    }

    [HttpGet("{id:guid}/anulacion/pdf"), Authorize(Roles = Roles.AnularVenta + ",vendedor")]
    public async Task<IActionResult> Pdf(Guid id)
    {
        var q = servicio.Consulta.AsNoTracking().Include(v => v.Cliente).Where(v => v.Id == id && v.Anulacion != null);
        if (User.FindFirst("rol")?.Value == Roles.Vendedor) q = q.Where(v => v.Vendedor.UsuarioId == UsuarioId);
        var v = await q.SingleOrDefaultAsync();
        if (v == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return File(RecepcionPagoPdf.Constancia(v), "application/pdf", $"AV-{v.Anulacion!.OperacionId}.pdf");
    }

    [HttpGet("anulaciones"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Reporte(DateOnly desde, DateOnly hasta)
    {
        if (desde > hasta || hasta == DateOnly.MaxValue) return BadRequest();
        var inicio = desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(3);
        var fin = hasta.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(3);
        var ventas = await servicio.Consulta.AsNoTracking().Include(v => v.Cliente).Include(v => v.Vendedor)
            .Where(v => v.AnuladaEn >= inicio && v.AnuladaEn < fin).OrderByDescending(v => v.AnuladaEn).ToListAsync();
        var registradas = db.Ventas.Where(v => v.FechaCreacion >= inicio && v.FechaCreacion < fin);
        return Ok(new { registradas = await registradas.CountAsync(), anuladasAlCierre = await registradas.CountAsync(v => v.AnuladaEn < fin),
            items = ventas.Select(v => new { v.Id, v.NroRemito, v.AnuladaEn, v.Total, cliente = v.Cliente.Nombre, vendedor = v.Vendedor.Nombre,
                v.Anulacion!.Responsable, v.Anulacion.Motivo, v.Anulacion.Liberado, fiscal = AnulacionService.EstadoFiscal(v), lineas = AnulacionService.Lineas(v) }) });
    }

    [HttpGet("anulaciones/pendientes"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Pendientes()
    {
        var pendientes = await db.AnulacionesVenta.AsNoTracking().Where(a => a.Venta.Comprobantes.Any(c =>
            (c.Tipo == 3 && c.EfectoComercial == "anular_venta" && c.Estado != "autorizado") ||
            (c.Tipo == 1 && c.Numero != null && c.Estado != "autorizado")))
            .OrderBy(a => a.FechaHecho).Select(a => new { a.VentaId, a.Venta.NroRemito, a.FechaHecho, cliente = a.Venta.Cliente.Nombre })
            .ToListAsync();
        return Ok(pendientes);
    }

    [HttpGet("reparto-anulado"), Authorize(Roles = Roles.Repartidor)]
    public async Task<IActionResult> Avisos() => Ok(await db.Ventas.Where(v => v.RepartidorId == UsuarioId &&
        v.AnuladaEn >= DateTime.UtcNow.AddDays(-2) && v.FechaEntregado == null)
        .Select(v => new { v.Id, v.NroRemito, cliente = v.Cliente.Nombre }).ToListAsync());
}
