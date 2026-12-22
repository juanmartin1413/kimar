using System.Security.Claims;
using System.Text.Json;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.Entities;
using KimarApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

public record CorregirPago(Guid OperacionId, string Version, string Motivo, List<AplicacionPagoRequest> Imputaciones);

[ApiController, Route("api/cobranzas/pagos"), Authorize(Roles = Roles.Gestion)]
public class CorreccionesPagoController(KimarDbContext db, VentaService ventas) : ControllerBase
{
    private Guid Usuario => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<PagoCliente?> Pago(Guid id) => await db.PagosCliente
        .Include(p => p.Imputaciones).ThenInclude(i => i.Cobranza).ThenInclude(c => c.Venta)
        .SingleOrDefaultAsync(p => p.Id == id && p.AnuladoEn == null);

    private static List<ImputacionPago> Activas(PagoCliente p) =>
        p.Imputaciones.Where(i => i.RevertidaEn == null).OrderBy(i => i.Id).ToList();

    private static string Version(PagoCliente p, List<Cobranza> deudas) => ComisionService.Hash(new {
        p.Id, p.Monto, activas = Activas(p).Select(i => new { i.Id, i.CobranzaId, i.Monto }),
        saldos = deudas.OrderBy(c => c.Id).Select(c => new { c.Id, saldo = CobranzaRules.Saldo(c),
            fecha = CobranzaRules.Operacion(c), entrega = c.Venta?.EstadoEntrega })
    });

    [HttpGet("{id:guid}/correccion")]
    public async Task<IActionResult> Preview(Guid id)
    {
        var p = await Pago(id);
        if (p == null) return NotFound();
        var deudas = await Cuentas.Deudas(db, p.ClienteId, p.GrupoId);
        var activas = Activas(p);
        var filas = deudas.Union(activas.Select(i => i.Cobranza))
            .OrderBy(CobranzaRules.Operacion).ThenBy(c => c.FechaCreacion).ThenBy(c => c.Id)
            .Select(c => {
                var aplicado = activas.Where(i => i.CobranzaId == c.Id).Sum(i => i.Monto);
                return CobranzaRules.Fila(c, CobranzaRules.Saldo(c) + aplicado, aplicado);
            }).Where(f => f.Saldo > 0);
        return Ok(new { version = Version(p, deudas), deudas = filas,
            redistribuible = activas.All(i => deudas.Contains(i.Cobranza)) });
    }

    [HttpPost("{id:guid}/anular")]
    public Task<IActionResult> Anular(Guid id, CorregirPago req) => Guardar(id, req, true);

    [HttpPost("{id:guid}/redistribuir")]
    public Task<IActionResult> Redistribuir(Guid id, CorregirPago req) => Guardar(id, req, false);

    private async Task<IActionResult> Guardar(Guid id, CorregirPago req, bool anular)
    {
        if (req.OperacionId == Guid.Empty || string.IsNullOrWhiteSpace(req.Motivo) || req.Motivo.Length > 500 ||
            req.Imputaciones == null || anular && req.Imputaciones.Count != 0)
            return BadRequest(new { error = "Revisá la operación y el motivo (hasta 500 caracteres)." });

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE \"Ventas\", \"ItemsVenta\", \"Cobranzas\", \"Vendedores\", \"PagosCliente\", \"RecepcionesPago\" IN SHARE ROW EXCLUSIVE MODE");
        var huella = ComisionService.Hash(new { id, req, anular });
        var previa = await db.CorreccionesPago.FindAsync(req.OperacionId);
        if (previa != null) return previa.Huella == huella && previa.UsuarioId == Usuario
            ? Ok(new { id }) : Conflict(new { error = "La operación ya fue utilizada." });

        var p = await Pago(id);
        if (p == null) return Conflict(new { error = "El pago ya no está vigente." });
        var deudas = await Cuentas.Deudas(db, p.ClienteId, p.GrupoId);
        var activas = Activas(p);
        if (Version(p, deudas) != req.Version || !anular && activas.Any(i => !deudas.Contains(i.Cobranza)))
            return Conflict(new { error = "Cambió la cuenta. Volvé a consultar el pago." });

        var monto = req.Imputaciones.Sum(i => i.Monto);
        if (monto > p.Monto) return BadRequest(new { error = "El importe supera el ingreso." });
        var anteriores = activas.GroupBy(i => i.CobranzaId).ToDictionary(g => g.Key, g => g.Sum(i => i.Monto));
        var auditoria = new CorreccionPago { Id = req.OperacionId, PagoId = id, UsuarioId = Usuario,
            Anulacion = anular, Motivo = req.Motivo.Trim(), Huella = huella,
            Antes = JsonSerializer.Serialize(activas.Select(i => new { i.Id, i.CobranzaId, i.Monto })),
            Despues = JsonSerializer.Serialize(req.Imputaciones) };

        // Liberar el saldo en memoria para validar la distribución completa antes de persistir.
        foreach (var i in activas) i.RevertidaEn = auditoria.Creado;
        if (req.Imputaciones.Count > 0) CobranzaRules.ValidarAplicaciones(deudas, monto, req.Imputaciones);
        var nuevas = req.Imputaciones.ToDictionary(i => i.CobranzaId, i => i.Monto);
        var cambios = anteriores.Keys.Union(nuevas.Keys)
            .Where(k => anteriores.GetValueOrDefault(k) != nuevas.GetValueOrDefault(k)).ToHashSet();
        if (!anular && cambios.Count == 0) return BadRequest(new { error = "La distribución no cambió." });
        foreach (var i in activas.Where(i => !cambios.Contains(i.CobranzaId))) i.RevertidaEn = null;
        foreach (var i in req.Imputaciones.Where(i => cambios.Contains(i.CobranzaId)))
            db.ImputacionesPago.Add(new ImputacionPago { PagoId = id, CobranzaId = i.CobranzaId,
                Monto = i.Monto, UsuarioId = Usuario, FechaAplicacion = ComisionService.Hoy });
        if (anular) p.AnuladoEn = auditoria.Creado;
        db.CorreccionesPago.Add(auditoria);
        await db.SaveChangesAsync();
        foreach (var venta in deudas.Union(activas.Select(i => i.Cobranza)).Where(c => cambios.Contains(c.Id) && c.VentaId.HasValue)
            .Select(c => c.VentaId!.Value).Distinct())
            await ventas.RecalcularEstadoAsync(venta);
        await tx.CommitAsync();
        return Ok(new { id });
    }
}
