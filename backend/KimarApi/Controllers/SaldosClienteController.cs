using System.Security.Claims;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.Entities;
using KimarApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace KimarApi.Controllers;
public record AplicarSaldoRequest(Guid OperacionId, string Version, List<AplicacionPagoRequest> Imputaciones);
[ApiController, Route("api/saldos-cliente"), Authorize(Roles = Roles.Comercial)]
public class SaldosClienteController(KimarDbContext db, VentaService ventas) : ControllerBase
{
    private Guid UsuarioId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IQueryable<PagoCliente> Pagos => db.PagosCliente.Where(p => User.FindFirst("rol")!.Value != "vendedor" || db.Vendedores.Any(v => v.UsuarioId == UsuarioId && v.Id == p.Cliente.VendedorId));
    private static string Version(List<Cobranza> deudas, decimal disponible) => ComisionService.Hash(new { disponible, deudas = deudas.OrderBy(d => d.Id).Select(d => new { d.Id, saldo = CobranzaRules.Saldo(d) }) });
    private Task<List<Cobranza>> Deudas(Guid clienteId) => db.Cobranzas.Include(c => c.Venta).Include(c => c.Imputaciones).Where(c => c.ClienteId == clienteId && c.Estado != "cancelado" && c.Venta != null && c.Venta.CreditoAplicado == 0).ToListAsync();
    [HttpGet]
    public async Task<IActionResult> Listar(Guid? clienteId = null) {
        var pagos = await Pagos.Where(p => !clienteId.HasValue || p.ClienteId == clienteId).Select(p => new { p.Id, p.ClienteId, clienteNombre = p.Cliente.Nombre, p.Fecha, p.Monto, p.FormaPago, p.Observaciones, disponible = p.Monto - p.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto) }).Where(p => p.disponible > 0).ToListAsync();
        return Ok(pagos);
    }
    [HttpGet("{id:guid}"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Detalle(Guid id) {
        var p = await db.PagosCliente.Where(p => p.Id == id).Select(p => new { p.Id, p.ClienteId, clienteNombre = p.Cliente.Nombre, p.Fecha, p.Monto, p.FormaPago, p.Observaciones, disponible = p.Monto - p.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto) }).SingleOrDefaultAsync();
        return p == null ? NotFound() : Ok(p);
    }
    [HttpGet("resumen")]
    public async Task<IActionResult> Resumen() {
        var q = db.Clientes.Where(c => User.FindFirst("rol")!.Value != "vendedor" || db.Vendedores.Any(v => v.UsuarioId == UsuarioId && v.Id == c.VendedorId));
        return Ok(await q.Select(c => new { clienteId = c.Id, saldoAFavor = db.PagosCliente.Where(p => p.ClienteId == c.Id).Sum(p => p.Monto - p.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto)), pendienteRecepcion = db.RecepcionesPago.Where(r => r.ClienteId == c.Id && r.Estado == "pendiente").Sum(r => r.Monto) }).ToListAsync());
    }
    [HttpGet("ingresos"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Ingresos() => Ok(await db.PagosCliente.Select(p => new { p.Id, p.ClienteId, fecha = p.FechaIngreso ?? p.Fecha, p.Monto, p.FormaPago }).ToListAsync());
    [HttpPost("{id:guid}/previsualizar"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Preview(Guid id) {
        var p = await db.PagosCliente.Include(p => p.Imputaciones).SingleOrDefaultAsync(p => p.Id == id);
        if (p == null) return NotFound();
        var disponible = p.Monto - p.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto); var restante = disponible; var deudas = await Deudas(p.ClienteId);
        var filas = CobranzaRules.OrdenarPendientes(deudas).Select(c => { var saldo = CobranzaRules.Saldo(c); var aplicar = Math.Min(restante, saldo); restante -= aplicar; return new DeudaPagoDto(c.Id, c.VentaId, c.Venta?.NroRemito, c.Fecha, saldo, aplicar, c.Venta?.NroFactura); }).ToList();
        return Ok(new { version = Version(deudas, disponible), disponible, deudas = filas });
    }
    [HttpPost("{id:guid}/aplicar"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Aplicar(Guid id, AplicarSaldoRequest req) {
        if (req.OperacionId == Guid.Empty) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE \"Ventas\", \"ItemsVenta\", \"Cobranzas\", \"Vendedores\", \"PagosCliente\" IN SHARE ROW EXCLUSIVE MODE");
        var huella = ComisionService.Hash(new { id, req });
        var previa = await db.AplicacionesSaldo.FindAsync(req.OperacionId);
        if (previa != null) return previa.Huella == huella && previa.UsuarioId == UsuarioId ? Ok(new { id = previa.Id }) : Conflict(new { error = "Operación utilizada con otros datos." });
        var p = await db.PagosCliente.Include(p => p.Imputaciones).SingleOrDefaultAsync(p => p.Id == id);
        if (p == null) return NotFound();
        var disponible = p.Monto - p.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto); var deudas = await Deudas(p.ClienteId);
        if (req.Version != Version(deudas, disponible)) return Conflict(new { error = "Cambió el saldo. Revisá la distribución." });
        var monto = req.Imputaciones.Sum(i => i.Monto);
        if (monto <= 0 || monto > disponible) return BadRequest(new { error = "Importe no disponible." });
        CobranzaRules.ValidarAplicaciones(deudas, monto, req.Imputaciones);
        db.AplicacionesSaldo.Add(new AplicacionSaldo { Id = req.OperacionId, PagoId = id, UsuarioId = UsuarioId, Huella = huella, Monto = monto });
        foreach (var i in req.Imputaciones) db.ImputacionesPago.Add(new ImputacionPago { PagoId = p.Id, CobranzaId = i.CobranzaId, Monto = i.Monto, FechaAplicacion = ComisionService.Hoy, UsuarioId = UsuarioId, AplicacionSaldoId = req.OperacionId });
        await db.SaveChangesAsync();
        foreach (var venta in deudas.Where(d => d.VentaId.HasValue && req.Imputaciones.Any(i => i.CobranzaId == d.Id)).Select(d => d.VentaId!.Value).Distinct()) await ventas.RecalcularEstadoAsync(venta);
        await tx.CommitAsync(); return Ok(new { id = req.OperacionId });
    }
}
