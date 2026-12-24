using System.Security.Claims;
using KimarApi.Data;
using KimarApi.Models;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Controllers;

[ApiController]
[Route("api/ventas")]
[Authorize]
public class VentasController(KimarDbContext db, StockService stockSvc, VentaService ventaSvc, FacturacionService fiscalSvc, FiscalConfig? config = null) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.Comercial)]
    public async Task<IActionResult> GetAll([FromQuery] string? estado, [FromQuery] Guid? clienteId, [FromQuery] bool cuentaCorriente = false, [FromQuery] string comercial = "vigente")
    {
        var rol = User.FindFirst("rol")?.Value;
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value!);

        var query = db.Ventas
            .Include(v => v.Cliente).Include(v => v.Vendedor).Include(v => v.Repartidor).Include(v => v.Comprobantes)
            .Include(v => v.Items).ThenInclude(i => i.Calidad)
            .Include(v => v.Cobranzas).ThenInclude(c => c.Cliente)
            .Include(v => v.Cobranzas).ThenInclude(c => c.Imputaciones).ThenInclude(i => i.Pago)
            .AsQueryable();

        if (rol == "vendedor")
        {
            var vendedor = await db.Vendedores.FirstOrDefaultAsync(v => v.UsuarioId == userId);
            query = vendedor is null ? query.Where(v => false)
                : cuentaCorriente ? query.Where(v => v.Cliente.VendedorId == vendedor.Id)
                : query.Where(v => v.VendedorId == vendedor.Id);
        }

        if (comercial == "vigente") query = query.Where(v => v.AnuladaEn == null);
        else if (comercial == "anulada") query = query.Where(v => v.AnuladaEn != null);
        else if (comercial != "todas") return BadRequest();
        if (estado is not null) query = query.Where(v => v.Estado == estado);
        if (clienteId.HasValue) query = query.Where(v => v.ClienteId == clienteId);

        var list = await query.OrderByDescending(v => v.FechaCreacion).ToListAsync();
        return Ok(list.Select(v => cuentaCorriente
            ? Map(v) with { FacturaDisponible = DocumentosCuenta.Disponible(DocumentosCuenta.FacturaVenta(v), config) }
            : Map(v)));
    }

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.Comercial)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var v = await db.Ventas
            .Include(x => x.Cliente).Include(x => x.Vendedor).Include(x => x.Repartidor).Include(x => x.Comprobantes)
            .Include(x => x.Items).ThenInclude(i => i.Calidad)
            .Include(x => x.Cobranzas).ThenInclude(c => c.Cliente)
            .Include(x => x.Cobranzas).ThenInclude(c => c.Imputaciones).ThenInclude(i => i.Pago)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        if (User.FindFirst("rol")?.Value == Roles.Vendedor)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            if (!await db.Vendedores.AnyAsync(x => x.UsuarioId == userId && x.Id == v.VendedorId)) return NotFound();
        }
        return Ok(Map(v));
    }

    // Listado para el depósito: qué hay que preparar por fecha de entrega. Sin precios ni cobranzas.
    [HttpGet("preparacion")]
    [Authorize(Roles = Roles.Preparacion)]
    public async Task<IActionResult> GetPreparacion([FromQuery] DateOnly desde, [FromQuery] DateOnly hasta)
    {
        if (hasta < desde) return BadRequest(new { error = "El rango de fechas es inválido." });
        if (hasta.DayNumber - desde.DayNumber > 31) return BadRequest(new { error = "El rango máximo es de 31 días." });

        var list = await db.Ventas
            .Include(v => v.Cliente).Include(v => v.Vendedor).Include(v => v.Repartidor)
            .Include(v => v.Items).ThenInclude(i => i.Producto)
            .Include(v => v.Items).ThenInclude(i => i.Calidad)
            .Where(v => v.AnuladaEn == null && v.FechaEntrega >= desde && v.FechaEntrega <= hasta)
            .OrderBy(v => v.FechaEntrega).ThenBy(v => v.Cliente.Nombre)
            .ToListAsync();

        return Ok(list.Select(v => new VentaPreparacionDto(
            v.Id, v.FechaEntrega, v.Cliente?.Nombre ?? "", v.Vendedor?.Nombre ?? "", v.NroRemito, v.Observaciones,
            v.EstadoEntrega, v.RepartidorId, v.Repartidor?.Nombre, v.MedioEnvio,
            v.Items.Select(i => new ItemPreparacionDto(
                i.ProductoId, i.Producto?.Nombre ?? i.Descripcion, i.Descripcion,
                i.CalidadId, i.Calidad?.Nombre, i.Cantidad, i.Producto?.Unidad ?? "kg")).ToList(), v.HoraEntregaDesde, v.HoraEntregaHasta, v.DireccionEntrega)));
    }

    [HttpPost("factura/preview")]
    [Authorize(Roles = Roles.AltaVenta)]
    public async Task<IActionResult> PreviewFactura(PreviewFacturaRequest req)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        return Ok(FacturacionService.Map(await fiscalSvc.PreviewAsync(req, userId)));
    }

    [HttpGet("{ventaId:guid}/factura/estado-alta")]
    [Authorize(Roles = Roles.AltaVenta)]
    public async Task<IActionResult> EstadoFacturaAlta(Guid ventaId)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var estado = await db.ComprobantesFiscales.Where(c => c.VentaId == ventaId && c.UsuarioId == userId
            && c.Origen == "venta" && c.Tipo == 1 && c.ReemplazaId == null)
            .Select(c => new { estado = c.Estado }).SingleOrDefaultAsync();
        return estado is null ? NotFound() : Ok(estado);
    }

    [HttpPost]
    [Authorize(Roles = Roles.AltaVenta)]
    public async Task<IActionResult> Create([FromBody] CreateVentaRequest req)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value!);
        var esEncargado = User.FindFirst("rol")?.Value == Roles.Encargado;
        FiscalRules.ValidateItems(req.Items);
        if (!CobranzaRules.HorarioValido(req.FechaEntrega, req.HoraEntregaDesde, req.HoraEntregaHasta)) throw new FiscalException("Revisá la fecha y el horario de entrega.");
        if (req.Cobranzas?.Count > 0) throw new FiscalException("El compromiso se genera automáticamente. Registrá los pagos desde Cobranzas.");
        if (req.EmitirFactura && (req.OperacionId is null || req.BorradorFiscalId is null))
            throw new FiscalException("Revisá y confirmá la factura antes de registrar la venta.");
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(FiscalRules.Serialize(req))));
        await using var tx = await db.Database.BeginTransactionAsync();
        if (req.OperacionId.HasValue)
        {
            var key = FiscalRules.LockKey("venta:" + req.OperacionId);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})");
            var existing = await db.Ventas.FirstOrDefaultAsync(v => v.OperacionId == req.OperacionId);
            if (existing is not null)
            {
                if (existing.HuellaOperacion != fingerprint) return Conflict(new { error = "Esta confirmación ya fue registrada con otros datos. Consultá la venta antes de volver a registrar." });
                return Ok(new { id = existing.Id, estadoFiscal = existing.EmitirFactura ? "pendiente" : "sin_factura" });
            }
        }
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == req.ClienteId && c.Activo);
        var habilitados = db.Vendedores.HabilitadosParaVenta();
        if (cliente is null || !await habilitados.AnyAsync(v => v.Id == req.VendedorId))
            throw new FiscalException("Cliente o vendedor inválido.");
        Guid? vendedorPedido = null;
        string? destinoPedido = null;
        if (req.PedidoId.HasValue)
        {
            var key = FiscalRules.LockKey("pedido:" + req.PedidoId);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})");
            var pedido = await db.Pedidos.FindAsync(req.PedidoId);
            if (pedido is null || pedido.Estado != "pendiente" || await db.Ventas.AnyAsync(v => v.PedidoId == req.PedidoId))
                throw new FiscalException("El pedido ya fue confirmado o no está disponible.");
            if (pedido.ClienteId != req.ClienteId) throw new FiscalException("El cliente debe coincidir con el pedido.");
            vendedorPedido = pedido.VendedorId;
            destinoPedido = pedido.DireccionEntrega;
            if (destinoPedido is not null && req.DireccionEntrega is not null && req.DireccionEntrega != destinoPedido)
                return Conflict(new { error = "Cambió la dirección del pedido. Actualizá el pedido antes de confirmar la venta." });
        }
        if (esEncargado)
        {
            var vendedorAsignado = await habilitados
                .Where(v => v.Id == vendedorPedido || v.Id == cliente.VendedorId || v.UsuarioId == userId)
                .OrderByDescending(v => vendedorPedido.HasValue && v.Id == vendedorPedido)
                .ThenByDescending(v => cliente.VendedorId.HasValue && v.Id == cliente.VendedorId)
                .Select(v => v.Id).FirstOrDefaultAsync();
            if (req.VendedorId != vendedorAsignado) return BadRequest(new { error = "Revisá el vendedor asignado al pedido o cliente." });
        }
        var destino = destinoPedido ?? DireccionesEntrega.Resolver(cliente, req.DireccionEntrega);
        ComprobanteFiscal? fiscal = req.EmitirFactura ? await fiscalSvc.ConfirmarBorradorAsync(req, userId) : null;

        var items = new List<ItemVenta>();
        foreach (var i in req.Items)
        {
            var resolucion = await stockSvc.ResolverCalidadVentaAsync(i.ProductoId, i.CalidadId);
            if (!resolucion.Ok)
                return BadRequest(new { error = resolucion.Error, productoId = i.ProductoId });

            items.Add(new ItemVenta
            {
                ProductoId = i.ProductoId,
                Unidad = await db.Productos.Where(p => p.Id == i.ProductoId).Select(p => p.Unidad).SingleAsync(),
                CalidadId = resolucion.CalidadId,
                Descripcion = i.Descripcion,
                Cantidad = i.Cantidad,
                PrecioUnitario = i.PrecioUnitario,
                Subtotal = FiscalRules.Money(i.Cantidad * i.PrecioUnitario)
            });
        }

        var total = items.Sum(i => i.Subtotal) + (fiscal?.Iva ?? 0);
        var plazo = await db.Clientes.Where(c => c.Id == req.ClienteId).Select(c => c.DiasPlazoPago).SingleAsync();
        var cobranzas = new List<Cobranza> { new() { ClienteId = req.ClienteId, Fecha = req.FechaEntrega.AddDays(plazo), Monto = total, FormaPago = "" } };

        var venta = new Venta
        {
            PedidoId = req.PedidoId,
            DireccionEntrega = destino,
            ClienteId = req.ClienteId,
            VendedorId = req.VendedorId,
            FechaEntrega = req.FechaEntrega, DiasPlazoPago = plazo,
            HoraEntregaDesde = req.HoraEntregaDesde, HoraEntregaHasta = req.HoraEntregaHasta,
            NroRemito = await ventaSvc.SiguienteNumeroRemitoAsync(),
            NroFactura = req.EmitirFactura ? null : req.NroFactura,
            EmitirFactura = req.EmitirFactura, Iva = fiscal?.Iva ?? 0,
            OperacionId = req.OperacionId, HuellaOperacion = fingerprint,
            Total = total,
            Observaciones = req.Observaciones,
            Items = items,
            Cobranzas = cobranzas
        };

        venta.Estado = ventaSvc.CalcularEstado(total, cobranzas);

        db.Ventas.Add(venta);
        if (fiscal is not null) fiscal.VentaId = venta.Id;

        // Mark pedido as confirmed
        if (req.PedidoId.HasValue)
        {
            var pedido = await db.Pedidos.FindAsync(req.PedidoId.Value);
            if (pedido is not null) pedido.Estado = "confirmado";
        }

        await db.SaveChangesAsync();

        // Register stock exits
        await stockSvc.RegistrarSalidaVentaAsync(venta, userId);
        await tx.CommitAsync();

        return CreatedAtAction(nameof(GetById), new { id = venta.Id }, new { id = venta.Id, estadoFiscal = req.EmitirFactura ? "pendiente" : "sin_factura" });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "admin,gestor")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateVentaRequest req)
    {
        var v = await db.Ventas.FindAsync(id);
        if (v is null) return NotFound();
        if (v.AnuladaEn != null) return Conflict(new { error = "La venta está anulada." });
        if (v.EmitirFactura && req.NroFactura is not null && req.NroFactura != v.NroFactura)
            throw new FiscalException("La numeración fiscal es automática y no puede modificarse.");
        if (req.NroRemito is not null) v.NroRemito = req.NroRemito;
        if (req.NroFactura is not null) v.NroFactura = req.NroFactura;
        if (req.Observaciones is not null) v.Observaciones = req.Observaciones;
        await db.SaveChangesAsync();
        return Ok(new { id = v.Id });
    }

    // Edición completa (ítems + stock, cabecera y plan de cobro). Solo administrador.
    [HttpPut("{id}/completa")]
    [Authorize(Roles = "admin,gestor")]
    public async Task<IActionResult> UpdateCompleta(Guid id, [FromBody] UpdateVentaCompletaRequest req)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value!);
        var r = await ventaSvc.ActualizarVentaCompletaAsync(id, req, userId, User.IsInRole("admin"));
        if (r.NotFound) return NotFound();
        if (!r.Ok) return BadRequest(new { error = r.Error });
        return await GetById(id);
    }

    private static VentaDto Map(Venta v) => new(
        v.Id, v.PedidoId, v.ClienteId, v.Cliente?.Nombre ?? "", v.VendedorId, v.Vendedor?.Nombre ?? "",
        v.FechaEntrega, v.NroRemito, v.NroFactura, v.Total, v.Estado, v.Observaciones, v.FechaCreacion,
        v.Items.Select(i => new ItemVentaDto(i.Id, i.ProductoId, i.CalidadId, i.Calidad?.Nombre, i.Descripcion, i.Cantidad, i.PrecioUnitario, i.Subtotal)).ToList(),
        v.Cobranzas.SelectMany(CobranzaRules.Movimientos).ToList(),
        v.EstadoEntrega, v.RepartidorId, v.Repartidor?.Nombre, v.FechaEntregado, v.MedioEnvio,
        v.EmitirFactura, v.Iva, v.CreditoAplicado,
        v.Comprobantes.OrderByDescending(c => c.FechaCreacion).FirstOrDefault()?.Estado, v.DiasPlazoPago, v.HoraEntregaDesde, v.HoraEntregaHasta, v.DireccionEntrega,
        v.AnuladaEn == null ? "vigente" : "anulada", v.AnuladaEn, v.AnuladaEn == null ? null : AnulacionService.EstadoFiscal(v),
        Vencimiento: v.Cobranzas.Select(c => (DateOnly?)c.Fecha).Min() ?? v.FechaEntrega.AddDays(v.DiasPlazoPago));
}
