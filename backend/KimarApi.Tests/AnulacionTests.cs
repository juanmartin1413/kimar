using KimarApi.Models.Entities;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using KimarApi.Controllers;
using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class AnulacionTests
{
    static AnulacionService Servicio(Fixture f) => new(f.Db, new(f.Db));

    static async Task<SolicitudAnulacion> Revisar(Fixture f, params DestinoStock[] destinos)
    {
        f.Db.ChangeTracker.Clear();
        var s = Servicio(f);
        var v = await s.Consulta.AsNoTracking().SingleAsync(x => x.Id == f.Venta.Id);
        var rev = await s.Revisar(v);
        return new(Guid.NewGuid(), rev.Version, rev.Motivos[0], "Prueba", rev.Hoy, null, destinos.ToList());
    }

    [TestMethod]
    public async Task SinDeudaConSaldoDisponibleYAuditoria()
    {
        await using var f = await Fixture.Create();
        f.Venta.EmitirFactura = false;
        f.Venta.NroFactura = "externa";
        f.AddPago(35); await f.Db.SaveChangesAsync();
        var req = await Revisar(f);
        var ctx = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, f.User.ToString()), new Claim("rol", "admin")], "test")) } };
        var api = new AnulacionesController(Servicio(f), f.Db) { ControllerContext = ctx };
        await Assert.ThrowsExceptionAsync<FiscalException>(() => api.Confirmar(f.Venta.Id, req));
        await api.Confirmar(f.Venta.Id, req with { NcExterna = "NC externa 123" });
        var ventas = new VentaService(f.Db, new(f.Db));
        var saldos = new SaldosClienteController(f.Db, ventas) { ControllerContext = ctx };
        var cobros = new CobranzasController(f.Db, ventas) { ControllerContext = ctx };
        static JsonElement Body(IActionResult result) => JsonSerializer.SerializeToElement(((OkObjectResult)result).Value, FiscalRules.Json);
        Assert.AreEqual(35m, Body(await saldos.Resumen()).EnumerateArray().Single(s => s.GetProperty("clienteId").GetGuid() == f.Cliente.Id).GetProperty("saldoAFavor").GetDecimal());
        Assert.AreEqual(0m, Body(await cobros.Cuenta(f.Cliente.Id)).GetProperty("saldo").GetDecimal());
        Assert.AreEqual(0, Body(await api.Pendientes()).GetArrayLength());
        Assert.AreEqual(1, Body(await api.Reporte(FiscalRules.Hoy, FiscalRules.Hoy)).GetProperty("items").GetArrayLength());
        var auditoria = new TrazabilidadController(f.Db);
        Assert.AreEqual(35m, Body(await auditoria.Detalle(f.Cliente.Id, "anulacion_venta", f.Venta.Id)).GetProperty("detalle").GetProperty("liberado").GetDecimal());
        Assert.IsTrue((await new EntregaService(f.Db, null!).MarcarListoAsync(f.Venta.Id, null, null)).NotFound);
        Assert.IsInstanceOfType(await api.Pdf(f.Venta.Id), typeof(FileContentResult));
    }

    [TestMethod]
    public async Task MigracionConNcHistoricaNoCreaCreditosNiReemite()
    {
        await using var f = await Fixture.Create();
        var fc = Fixture.Document(f.Venta.Id, f.Cliente.Id);
        fc.Estado = "autorizado"; fc.Cae = "12345678901234"; fc.Numero = 1;
        f.Db.Add(fc); f.AddPago(40); await f.Db.SaveChangesAsync();
        var nc = await f.Service.CrearNcAsync(fc.Id, new("Histórica", "anular_venta"), f.User, default);
        nc.Estado = "autorizado"; nc.Cae = "12345678901235"; nc.Numero = 2;
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261217120000_ActualizarClientesDiciembre");
        await migrator.MigrateAsync();
        Assert.AreEqual(nc.Id, (await f.Db.AnulacionesVenta.SingleAsync()).OperacionId);
        Assert.IsNotNull((await f.Db.Ventas.SingleAsync()).AnuladaEn);
        Assert.IsNull((await f.Db.ImputacionesPago.SingleAsync()).RevertidaEn);
        Assert.AreEqual(2, await f.Db.ComprobantesFiscales.CountAsync());
        Assert.AreEqual(0, await f.Db.MovimientosStock.CountAsync());
    }

    [TestMethod]
    public async Task DosConfirmacionesConcurrentesSoloUnaAnulacion()
    {
        await using var f = await Fixture.Create();
        f.Venta.EmitirFactura = false;
        f.AddPago(50); await f.Db.SaveChangesAsync();
        var req = await Revisar(f);
        async Task<bool> Confirmar()
        {
            await using var db = new KimarDbContext(f.Options);
            try
            {
                await new AnulacionService(db, new(db)).Confirmar(f.Venta.Id, req with { OperacionId = Guid.NewGuid() }, f.User);
                return true;
            }
            catch (FiscalException) { return false; }
        }
        var resultados = await Task.WhenAll(Confirmar(), Confirmar());
        Assert.AreEqual(1, resultados.Count(r => r));
        Assert.AreEqual(50m, (await f.Db.AnulacionesVenta.SingleAsync()).Liberado);
    }

    [TestMethod]
    public async Task PagoCompartidoYReingresosParciales()
    {
        await using var f = await Fixture.Create();
        f.Venta.EmitirFactura = false;
        var producto = new Producto { Nombre = "Prueba" };
        f.Db.Add(new ItemVenta { Producto = producto, Venta = f.Venta, Cantidad = 10, Subtotal = 121, Descripcion = "Producto" });
        f.AddPago(40);
        var pago = f.Db.PagosCliente.Local.Single();
        pago.Monto = 70;
        var otra = new Venta { Cliente = f.Cliente, Vendedor = f.Venta.Vendedor, Total = 30, FechaEntrega = FiscalRules.Hoy };
        f.Db.Add(new ImputacionPago { Pago = pago, Monto = 30, Cobranza = new() { Venta = otra, Cliente = f.Cliente, Monto = 30, Fecha = FiscalRules.Hoy } });
        await f.Db.SaveChangesAsync();
        var stock = new StockService(f.Db);
        await stock.RegistrarSalidaVentaAsync(f.Venta, f.User);
        var req = await Revisar(f, new DestinoStock(producto.Id, null, 5, 2));
        var s = Servicio(f);
        await s.Confirmar(f.Venta.Id, req, f.User);
        await s.Confirmar(f.Venta.Id, req, f.User);
        var a = await f.Db.AnulacionesVenta.SingleAsync();
        Assert.AreEqual(40m, a.Liberado);
        Assert.AreEqual(81m, a.DeudaCancelada);
        Assert.AreEqual(30m, await f.Db.ImputacionesPago.Where(i => i.RevertidaEn == null).SumAsync(i => i.Monto));
        Assert.AreEqual(70m, (await f.Db.PagosCliente.SingleAsync()).Monto);
        Assert.AreEqual(-5m, await stock.GetStockActualAsync(producto.Id));
        var devolucion = new ResolverDestino(Guid.NewGuid(), "Recuperado", [new(producto.Id, null, 3, 0)]);
        await s.Resolver(f.Venta.Id, devolucion, f.User);
        await s.Resolver(f.Venta.Id, devolucion, f.User);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => s.Resolver(f.Venta.Id, devolucion with { OperacionId = Guid.NewGuid() }, f.User));
        Assert.AreEqual(-2m, await stock.GetStockActualAsync(producto.Id));
        Assert.AreEqual(0, await f.Db.ComprobantesFiscales.CountAsync());
        var venta = await s.Consulta.Include(v => v.Cliente).SingleAsync(v => v.Id == f.Venta.Id);
        Assert.IsTrue(RecepcionPagoPdf.Constancia(venta).Length > 100);
    }

    [TestMethod]
    public async Task UnaNcConRechazoSinReactivarDeuda()
    {
        await using var f = await Fixture.Create();
        var fc = Fixture.Document(f.Venta.Id, f.Cliente.Id);
        fc.Estado = "autorizado"; fc.Cae = "12345678901234"; fc.Numero = 1;
        f.Db.Add(fc); f.AddPago(121); await f.Db.SaveChangesAsync();
        var req = await Revisar(f);
        await Servicio(f).Confirmar(f.Venta.Id, req, f.User);
        var nc = await f.Db.ComprobantesFiscales.SingleAsync(c => c.Tipo == 3);
        Assert.AreEqual(fc.Id, nc.ComprobanteOrigenId);
        Assert.AreEqual(fc.Total, nc.Total);
        await f.Processor(new FakeArca { Reject = true }).ProcessAsync(nc.Id, default);
        Assert.AreEqual("rechazado", nc.Estado);
        Assert.IsNotNull((await f.Db.Ventas.SingleAsync()).AnuladaEn);
        Assert.IsNotNull((await f.Db.ImputacionesPago.SingleAsync()).RevertidaEn);
        await Servicio(f).Confirmar(f.Venta.Id, req, f.User);
        Assert.AreEqual(1, await f.Db.ComprobantesFiscales.CountAsync(c => c.Tipo == 3));
    }

    [TestMethod]
    public async Task RespuestaPerdidaConsultaSinVolverAFacturar()
    {
        await using var f = await Fixture.Create();
        var fc = Fixture.Document(f.Venta.Id, f.Cliente.Id);
        f.Db.Add(fc); await f.Db.SaveChangesAsync();
        var arca = new FakeArca { LoseResponse = true };
        await f.Processor(arca).ProcessAsync(fc.Id, default);
        var req = await Revisar(f);
        await Servicio(f).Confirmar(f.Venta.Id, req, f.User);
        await f.Processor(arca).ProcessAsync(fc.Id, default);
        Assert.AreEqual(1, arca.Emissions);
        var nc = await f.Db.ComprobantesFiscales.SingleAsync(c => c.Tipo == 3);
        await f.Processor(arca).ProcessAsync(nc.Id, default);
        Assert.AreEqual("autorizado", nc.Estado);
        Assert.AreEqual(2, arca.Emissions);
    }

    [TestMethod]
    public async Task PreviewObsoletaYCierreDePendienteSinEmision()
    {
        await using var f = await Fixture.Create();
        var fc = Fixture.Document(f.Venta.Id, f.Cliente.Id);
        f.Db.Add(fc); await f.Db.SaveChangesAsync();
        var req = await Revisar(f);
        await f.Db.Ventas.Where(v => v.Id == f.Venta.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.EstadoEntrega, "listo"));
        await Assert.ThrowsExceptionAsync<FiscalException>(() => Servicio(f).Confirmar(f.Venta.Id, req, f.User));
        Assert.AreEqual(0, await f.Db.AnulacionesVenta.CountAsync());
        await Servicio(f).Confirmar(f.Venta.Id, await Revisar(f), f.User);
        var arca = new FakeArca();
        await f.Processor(arca).ProcessAsync(fc.Id, default);
        Assert.AreEqual(0, arca.Emissions);
        Assert.AreEqual("cancelado", (await f.Db.ComprobantesFiscales.SingleAsync()).Estado);
    }
}
