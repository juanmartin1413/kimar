using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

[ApiController]
[Route("api/cobranzas")]
[Authorize(Roles = Roles.Comercial)]
public class CobranzasController(KimarDbContext db, VentaService ventaSvc, FiscalConfig? config = null) : ControllerBase
{
    private IQueryable<Cobranza> Consulta() {
        var query = db.Cobranzas.Where(c => c.Venta == null || c.Venta.AnuladaEn == null).Include(c => c.FacturaLibre).Include(c => c.Cliente).Include(c => c.Venta)
            .Include(c => c.Imputaciones).ThenInclude(i => i.Pago).AsQueryable();
        if (User.FindFirst("rol")?.Value == Roles.Vendedor) {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            query = query.Where(c => db.Vendedores.Any(v => v.UsuarioId == userId && v.Id == c.Cliente.VendedorId));
        }
        return query;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? estado, [FromQuery] Guid? clienteId) {
        var query = Consulta();
        if (clienteId.HasValue) query = query.Where(c => c.ClienteId == clienteId);
        var list = await query.ToListAsync();
        return Ok(list.SelectMany(CobranzaRules.Movimientos).Where(c => estado == null || c.Estado == estado).OrderBy(c => c.Fecha));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id) {
        var compromiso = await Consulta().FirstOrDefaultAsync(c => c.Id == id);
        return compromiso is null ? NotFound() : Ok(CobranzaRules.Movimientos(compromiso));
    }

    [HttpGet("cuenta/{clienteId}")]
    public async Task<IActionResult> Cuenta(Guid clienteId) {
        var cliente = await db.Clientes.FindAsync(clienteId);
        if (cliente is null) return NotFound();
        if (User.FindFirst("rol")?.Value == Roles.Vendedor) {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            if (!await db.Vendedores.AnyAsync(v => v.UsuarioId == userId && v.Id == cliente.VendedorId)) return NotFound();
        }
        var compromisos = await Consulta().Where(c => c.ClienteId == clienteId).OrderBy(c => c.Fecha).ToListAsync();
        return Ok(new { saldo = compromisos.Sum(c => CobranzaRules.Saldo(c) - (c.Venta?.CreditoAplicado ?? 0)),
            operaciones = compromisos.Select(c => new { ventaId = c.VentaId, nroRemito = c.Venta?.NroRemito, vencimiento = c.Fecha,
                total = c.Monto, credito = c.Venta?.CreditoAplicado ?? 0, cobrado = c.PagadoHistorico + c.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto),
                saldo = CobranzaRules.Saldo(c) - (c.Venta?.CreditoAplicado ?? 0),
                pagos = c.Imputaciones.Where(i => i.RevertidaEn == null).Select(i => new { id = i.PagoId, fecha = i.Pago.Fecha, monto = i.Monto, formaPago = i.Pago.FormaPago }) }) });
    }

    // Autorizar por la cartera de la deuda y resolver siempre el vínculo fiscal actual.
    [HttpGet("externas/{id:guid}/factura/pdf")]
    public async Task<IActionResult> FacturaLibre(Guid id)
    {
        var factura = await Consulta().AsNoTracking()
            .Where(c => c.Id == id && c.DetalleExterno != null && c.FacturaLibreId != null)
            .Select(c => c.FacturaLibre).SingleOrDefaultAsync();
        if (factura is not { Origen: "libre", Tipo: 1, Estado: "autorizado" }) return NotFound();
        if (!DocumentosCuenta.Disponible(factura, config))
            return Conflict(new { error = "El PDF todavía no está disponible." });
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(Path.GetFullPath(Path.Combine(config!.StorageRoot, factura.RutaPdf!)),
            "application/pdf", $"FC-A-{factura.PuntoVenta:D5}-{factura.Numero:D8}.pdf");
    }

    [HttpGet("externas")]
    public async Task<IActionResult> Externas(Guid? clienteId = null)
    {
        var lista = await Consulta().AsNoTracking().Where(c => c.DetalleExterno != null && (!clienteId.HasValue || c.ClienteId == clienteId))
            .OrderByDescending(c => c.FechaOperacion).ToListAsync();
        return Ok(lista.Select(c => new {
            facturaDisponible = DocumentosCuenta.Disponible(c.FacturaLibre, config),
            c.Id, c.FacturaLibreId, c.RevisionId, c.ClienteId, clienteNombre = c.Cliente.Nombre, c.Estado,
            origen = CobranzaRules.Origen(c), nroFactura = CobranzaRules.Factura(c),
            datos = FiscalRules.Deserialize<CargaDeuda>(c.DetalleExterno!),
            saldo = CobranzaRules.Saldo(c), editable = c.FacturaLibreId == null && c.Imputaciones.Count == 0,
            pagos = c.Imputaciones.Where(i => i.RevertidaEn == null).Select(i => new { i.PagoId, i.Pago.Fecha, i.Pago.FormaPago, i.Monto })
        }));
    }

    [HttpGet("coincidencias"), Authorize(Roles = Roles.Gestion)]
    public async Task<IActionResult> Coincidencias(Guid? clienteId, Guid? grupoId, decimal monto, DateOnly fecha, string formaPago)
    {
        if (fecha == default || monto <= 0) return BadRequest();
        return Ok(await Cuentas.Coincidencias(db, clienteId, grupoId, monto, fecha, formaPago)
            .OrderByDescending(p => p.Fecha).Select(p => new { p.Id, p.Fecha,
                usuario = db.Usuarios.Where(u => u.Id == p.UsuarioId).Select(u => u.Nombre).FirstOrDefault() }).ToListAsync());
    }

    [HttpGet("pagos")]
    [Authorize(Roles = "admin,gestor")]
    public async Task<IActionResult> Pagos() {
        var recepciones = await db.RecepcionesPago.Where(r => r.PagoId != null).ToDictionaryAsync(r => r.PagoId!.Value, r => (Guid?)r.Id);
        var usuarios = await db.Usuarios.ToDictionaryAsync(u => u.Id, u => u.Nombre);
        var pagos = await db.PagosCliente.AsSplitQuery().Include(p => p.Correcciones).Include(p => p.Grupo).Include(p => p.Cliente).Include(p => p.Imputaciones).ThenInclude(i => i.Cobranza).ThenInclude(c => c.Venta)
            .Include(p => p.Imputaciones).ThenInclude(i => i.Cobranza).ThenInclude(c => c.Cliente)
            .Include(p => p.Imputaciones).ThenInclude(i => i.Cobranza).ThenInclude(c => c.FacturaLibre)
            .OrderByDescending(p => p.Fecha).ThenByDescending(p => p.FechaCreacion).ToListAsync();
        return Ok(pagos.Select(p => new { p.Id, p.AnuladoEn, p.DuplicadoConfirmado,
            recepcionId = recepciones.GetValueOrDefault(p.Id),
            correcciones = p.Correcciones.OrderByDescending(c => c.Creado).Select(c => new { c.Creado, c.Anulacion, c.Motivo, usuario = usuarios.GetValueOrDefault(c.UsuarioId) ?? "Mantenimiento" }),
            p.ClienteId, p.GrupoId, clienteNombre = p.GrupoId != null ? p.Grupo!.Nombre : p.Cliente.Nombre, p.Fecha, p.Monto, p.FormaPago, p.Observaciones,
            imputaciones = p.Imputaciones.Where(i => i.RevertidaEn == null).Select(i => new { i.CobranzaId, i.Cobranza.VentaId, i.Cobranza.ClienteId, clienteNombre = i.Cobranza.Cliente.Nombre, nroRemito = i.Cobranza.Venta?.NroRemito ?? i.Cobranza.RemitoExterno, nroFactura = CobranzaRules.Factura(i.Cobranza), i.Monto }) }));
    }



    private static string Version(List<Cobranza> deudas) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        FiscalRules.Serialize(deudas.OrderBy(c => c.Id).Select(c => new { c.Id, c.Fecha, saldo = CobranzaRules.Saldo(c).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) })))));

    [HttpPost("previsualizar")]
    [Authorize(Roles = "admin,gestor")]
    public async Task<IActionResult> Preview(PreviewPagoRequest req) {
        var deudas = await Cuentas.Deudas(db, req.ClienteId, req.GrupoId);
        return Ok(new { version = Version(deudas), deudas = CobranzaRules.Proponer(deudas, req.Monto, req.PrioridadId, req.GrupoId.HasValue) });
    }

    [HttpPost("pagos")]
    [Authorize(Roles = "admin,gestor")]
    public async Task<IActionResult> Confirmar(ConfirmarPagoRequest req) {
        if (req.OperacionId == Guid.Empty || req.Fecha == default || req.FormaPago is not ("efectivo" or "transferencia" or "cheque") || req.Observaciones?.Length > 500)
            return BadRequest(new { error = "Revisá los datos del pago." });
        // Mantener la huella de reintentos de clientes previos a los grupos.
        var huella = req.GrupoId == null
            ? ComisionService.Hash(new { req.OperacionId, req.ClienteId, req.Fecha, req.Monto, req.FormaPago, req.Observaciones, req.Version, req.Imputaciones })
            : ComisionService.Hash(new { req.OperacionId, req.ClienteId, req.Fecha, req.Monto, req.FormaPago, req.Observaciones, req.Version, req.Imputaciones, req.GrupoId });
        await using var tx = await db.Database.BeginTransactionAsync();
        // Mismo orden de bloqueo que edición y liquidación de comisiones. También bloquea las escrituras fiscales.
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE \"Ventas\", \"ItemsVenta\", \"Cobranzas\", \"Vendedores\", \"PagosCliente\" IN SHARE ROW EXCLUSIVE MODE");
        var existente = await db.PagosCliente.FirstOrDefaultAsync(p => p.OperacionId == req.OperacionId);
        if (existente is not null) return existente.Huella == huella ? Ok(new { id = existente.Id }) : Conflict(new { error = "La operación ya fue registrada con otros datos." });
        var deudas = await Cuentas.Deudas(db, req.ClienteId, req.GrupoId);
        if (Version(deudas) != req.Version) return Conflict(new { error = "Cambió el estado de cuenta. Actualizá y revisá la distribución antes de confirmar." });
        CobranzaRules.Proponer(deudas, req.Monto, null, req.GrupoId.HasValue);
        var aplicado = req.Imputaciones.Sum(i => i.Monto);
        if (aplicado > req.Monto) return BadRequest(new { error = "La distribución supera el ingreso." });
        if (!req.GrupoId.HasValue || req.Imputaciones.Count > 0)
            CobranzaRules.ValidarAplicaciones(deudas, req.GrupoId.HasValue ? aplicado : req.Monto, req.Imputaciones);
        var coincidencias = await Cuentas.Coincidencias(db, req.ClienteId, req.GrupoId, req.Monto, req.Fecha, req.FormaPago).Select(p => p.Id).ToListAsync();
        if (coincidencias.Except(req.Coincidencias ?? []).Any())
            return Conflict(new { error = "Posible pago duplicado. Revisá las coincidencias antes de confirmar." });
        var pago = new PagoCliente { DuplicadoConfirmado = coincidencias.Count > 0, OperacionId = req.OperacionId, Huella = huella, ClienteId = req.GrupoId.HasValue ? null : req.ClienteId, GrupoId = req.GrupoId,
            UsuarioId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value), Fecha = req.Fecha, Monto = req.Monto,
            FormaPago = req.FormaPago, Observaciones = req.Observaciones,
            Imputaciones = req.Imputaciones.Select(i => new ImputacionPago { CobranzaId = i.CobranzaId, Monto = i.Monto }).ToList() };
        db.PagosCliente.Add(pago);
        await db.SaveChangesAsync();
        foreach (var ventaId in deudas.Where(c => c.VentaId.HasValue && req.Imputaciones.Any(i => i.CobranzaId == c.Id)).Select(c => c.VentaId!.Value).Distinct())
            await ventaSvc.RecalcularEstadoAsync(ventaId);
        await tx.CommitAsync();
        return Ok(new { id = pago.Id });
    }
}
