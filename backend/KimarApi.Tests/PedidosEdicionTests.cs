using System.Security.Claims;
using KimarApi.Controllers;
using KimarApi.Data;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class PedidosEdicionTests
{
    private static PedidosController Controller(KimarDbContext db, Guid usuario) => new(db) {
        ControllerContext = new() { HttpContext = new DefaultHttpContext {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, usuario.ToString()), new Claim("rol", "vendedor")], "test"))
        } }
    };

    private static async Task<(Pedido Pedido, CreatePedidoRequest Request)> Preparar(Fixture f)
    {
        f.Cliente.Vendedor = f.Venta.Vendedor;
        f.Venta.Vendedor.UsuarioId = f.User;
        var producto = new Producto { Nombre = "Langostino", Unidad = "kg" };
        f.Db.Add(producto);
        var pedido = new Pedido { Cliente = f.Cliente, Vendedor = f.Venta.Vendedor,
            Fecha = FiscalRules.Hoy, FechaEntrega = FiscalRules.Hoy.AddDays(1), Observaciones = "Original",
            Items = [new() { Producto = producto, ProductoNombre = producto.Nombre, Cantidad = 1, PrecioUnitario = 100, Subtotal = 100 }] };
        f.Db.Add(pedido); await f.Db.SaveChangesAsync();
        return (pedido, new(f.Cliente.Id, f.Venta.VendedorId, FiscalRules.Hoy.AddDays(-1), "",
            [new(producto.Id, "Nombre no confiable", 2.5m, 150)], FiscalRules.Hoy.AddDays(2), new(10, 0), new(12, 0)));
    }

    [TestMethod]
    public async Task DestinoDelPedidoLlegaAlRemitoAunqueCambieLaFicha()
    {
        await using var f = await Fixture.Create();
        var (pedido, req) = await Preparar(f);
        f.Cliente.Calle = "Local 123";
        const string deposito = "Deposito 456, CABA";
        f.Cliente.DireccionesAlternativas = [deposito];
        await f.Db.SaveChangesAsync();
        var pedidos = Controller(f.Db, f.User);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => pedidos.Create(req));
        await Assert.ThrowsExceptionAsync<FiscalException>(() => pedidos.Create(req with { DireccionEntrega = "Otra calle" }));
        await pedidos.UpdateCompleto(pedido.Id, req with { DireccionEntrega = deposito });
        f.Cliente.DireccionesAlternativas = [];
        await f.Db.SaveChangesAsync();
        Assert.AreEqual("Local 123", DireccionesEntrega.Resolver(f.Cliente, null));

        var stock = new StockService(f.Db);
        var ventas = new VentasController(f.Db, stock, new VentaService(f.Db, stock), f.Service)
            { ControllerContext = pedidos.ControllerContext };
        var venta = new CreateVentaRequest(pedido.Id, f.Cliente.Id, pedido.VendedorId, req.FechaEntrega,
            null, null, [new(req.Items[0].ProductoId, "Langostino", 2, 150)]);
        Assert.IsInstanceOfType(await ventas.Create(venta with { DireccionEntrega = "Local 123" }), typeof(ConflictObjectResult));
        Assert.IsInstanceOfType(await ventas.Create(venta), typeof(CreatedAtActionResult));
        var guardada = await f.Db.Ventas.Include(v => v.Cliente).Include(v => v.Vendedor).Include(v => v.Items)
            .SingleAsync(v => v.PedidoId == pedido.Id);
        Assert.AreEqual(deposito, guardada.DireccionEntrega);
        StringAssert.Contains(System.Text.Encoding.Latin1.GetString(RemitoPdf.Render(guardada)), deposito);
        var preparacion = (OkObjectResult)await ventas.GetPreparacion(req.FechaEntrega, req.FechaEntrega);
        Assert.AreEqual(deposito, ((IEnumerable<VentaPreparacionDto>)preparacion.Value!).Single().DireccionEntrega);
        guardada.EstadoEntrega = KimarApi.Models.EstadosEntrega.Listo;
        await f.Db.SaveChangesAsync();
        var reparto = new EntregasController(f.Db, null!, null!) { ControllerContext = pedidos.ControllerContext };
        var entregas = (OkObjectResult)await reparto.GetAll(req.FechaEntrega, req.FechaEntrega);
        Assert.AreEqual(deposito, ((IEnumerable<VentaEntregaDto>)entregas.Value!).Single().DireccionEntrega);
    }

    [TestMethod]
    public async Task VendedorEditaPedidoPropioYSeGuardanTodosLosDatos()
    {
        await using var f = await Fixture.Create(); var (pedido, req) = await Preparar(f);
        var otroCliente = new Cliente { Nombre = "Otro propio", VendedorId = pedido.VendedorId };
        f.Db.Add(otroCliente); await f.Db.SaveChangesAsync();
        await using var db = new KimarDbContext(f.Options);
        Assert.IsInstanceOfType(await Controller(db, f.User).UpdateCompleto(pedido.Id, req with { ClienteId = otroCliente.Id }), typeof(OkObjectResult));
        f.Db.ChangeTracker.Clear();
        var guardado = await f.Db.Pedidos.Include(p => p.Items).SingleAsync();
        Assert.AreEqual("pendiente", guardado.Estado);
        Assert.AreEqual(otroCliente.Id, guardado.ClienteId);
        Assert.AreEqual(req.Fecha, guardado.Fecha);
        Assert.AreEqual(req.FechaEntrega, guardado.FechaEntrega);
        Assert.AreEqual(req.HoraEntregaDesde, guardado.HoraEntregaDesde);
        Assert.AreEqual(req.HoraEntregaHasta, guardado.HoraEntregaHasta);
        Assert.AreEqual("", guardado.Observaciones);
        Assert.AreEqual(1, guardado.Items.Count);
        Assert.AreEqual("Langostino", guardado.Items.Single().ProductoNombre);
        Assert.AreEqual(375m, guardado.Items.Single().Subtotal);
        Assert.AreEqual(0, await f.Db.MovimientosStock.CountAsync());
    }

    [TestMethod]
    public async Task NoPermitePedidosAjenosCambiarVendedorNiClienteAjeno()
    {
        await using var f = await Fixture.Create(); var (pedido, req) = await Preparar(f);
        var controller = Controller(f.Db, f.User);
        Assert.IsInstanceOfType(await Controller(f.Db, Guid.NewGuid()).UpdateCompleto(pedido.Id, req), typeof(NotFoundResult));
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req with { VendedorId = Guid.NewGuid() }), typeof(ForbidResult));
        var ajeno = new Cliente { Nombre = "Ajeno" }; f.Db.Add(ajeno); await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req with { ClienteId = ajeno.Id }), typeof(ForbidResult));
        Assert.AreEqual(100m, (await f.Db.ItemsPedido.SingleAsync()).Subtotal);
    }

    [TestMethod]
    public async Task RechazaCerradosVentaExistenteEImportesInvalidos()
    {
        await using var f = await Fixture.Create(); var (pedido, req) = await Preparar(f);
        var controller = Controller(f.Db, f.User);
        foreach (var estado in new[] { "confirmado", "cancelado" }) {
            pedido.Estado = estado; await f.Db.SaveChangesAsync();
            Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req), typeof(ConflictObjectResult));
        }
        pedido.Estado = "pendiente"; await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req with { Items = [] }), typeof(BadRequestObjectResult));
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req with { Items = [req.Items[0] with { Cantidad = -1 }] }), typeof(BadRequestObjectResult));
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req with { FechaEntrega = default }), typeof(BadRequestObjectResult));
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req with { HoraEntregaHasta = new(9, 0) }), typeof(BadRequestObjectResult));
        f.Venta.PedidoId = pedido.Id; await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await controller.UpdateCompleto(pedido.Id, req), typeof(ConflictObjectResult));
    }

    [TestMethod]
    public async Task ConfirmacionConcurrenteImpideEdicionDespuesDeEsperarBloqueo()
    {
        await using var f = await Fixture.Create(); var (pedido, req) = await Preparar(f);
        await using var confirmacion = new KimarDbContext(f.Options);
        await using var tx = await confirmacion.Database.BeginTransactionAsync();
        var key = FiscalRules.LockKey("pedido:" + pedido.Id);
        await confirmacion.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})");
        await confirmacion.Pedidos.Where(p => p.Id == pedido.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Estado, "confirmado"));
        await using var edicion = new KimarDbContext(f.Options);
        var resultado = Controller(edicion, f.User).UpdateCompleto(pedido.Id, req);
        await tx.CommitAsync();
        Assert.IsInstanceOfType(await resultado, typeof(ConflictObjectResult));
        Assert.AreEqual(100m, (await f.Db.ItemsPedido.AsNoTracking().SingleAsync()).Subtotal);
    }
}
