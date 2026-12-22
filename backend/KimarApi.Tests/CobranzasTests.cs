using System.Security.Claims;
using System.Text.Json;
using KimarApi.Controllers;
using KimarApi.Data;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class CobranzasTests
{
    [TestMethod]
    public async Task GrupoQuatroConservaUnIngresoYSeparaHistoricos()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var cobros = Controller(db, f.User);
        var altas = new DeudasController(db) { ControllerContext = cobros.ControllerContext };
        var directorio = new Cliente { Nombre = "Directorio", Activo = true, VendedorId = f.Cliente.VendedorId };
        db.Clientes.Add(directorio);
        await db.SaveChangesAsync();
        var hoy = FiscalRules.Hoy;
        var grupo = Json(await altas.GuardarGrupo(new("Quatro", [f.Cliente.Id, directorio.Id]))).GetProperty("id").GetGuid();
        CargaDeuda Nueva(Guid cliente, decimal importe, int dias) =>
            new(Guid.NewGuid(), cliente, hoy.AddDays(-4), hoy.AddDays(dias), importe, [], []);
        var a = Nueva(f.Cliente.Id,207200,0);
        Json(await altas.Guardar(a));
        Json(await altas.Guardar(a));
        Json(await altas.Guardar(Nueva(directorio.Id,236800,1)));
        Json(await altas.Guardar(Nueva(f.Cliente.Id,256500,2) with {
            Items = [new("Cola","kg",10,14800),new("Calamar","kg",7,15500)] }));
        var vista = Json(await cobros.Preview(new(Guid.Empty,500000,null,grupo)));
        var apps = vista.GetProperty("deudas").EnumerateArray().Select(d =>
            new AplicacionPagoRequest(d.GetProperty("cobranzaId").GetGuid(),d.GetProperty("aplicar").GetDecimal())).ToList();
        CollectionAssert.AreEqual(new decimal[] {207200,236800,56000}, apps.Select(i=>i.Monto).ToArray());
        var pago = new ConfirmarPagoRequest(Guid.NewGuid(), Guid.Empty,hoy,500000,"transferencia",null,vista.GetProperty("version").GetString()!,apps,grupo);
        Json(await cobros.Confirmar(pago));
        Json(await cobros.Confirmar(pago));
        Assert.AreEqual(200500m,(await Cuentas.Deudas(db,null,grupo)).Sum(CobranzaRules.Saldo));
        Json(await altas.Guardar(Nueva(directorio.Id,100000,3) with { Historicos = [new(hoy,60000,"cheque")] }));
        Assert.AreEqual(240500m,(await Cuentas.Deudas(db,null,grupo)).Sum(CobranzaRules.Saldo));
        Assert.AreEqual(500000m,await db.PagosCliente.SumAsync(p=>p.Monto));
        Assert.AreEqual(1,Json(await cobros.Pagos()).GetArrayLength());
        Assert.AreEqual(4,Json(await cobros.Externas()).GetArrayLength());
        Assert.AreEqual(1,Json(await altas.Grupos()).GetArrayLength());
        var traza = new TrazabilidadController(db);
        Json(await traza.Listar(directorio.Id));
        var saldos = new SaldosClienteController(db,new VentaService(db,new StockService(db))) {ControllerContext=cobros.ControllerContext};
        Json(await saldos.Resumen());
        Json(await saldos.Listar());
        Json(await altas.GuardarGrupo(new("Quatro", [f.Cliente.Id], grupo)));
        Json(await altas.GuardarGrupo(new("Quatro", [f.Cliente.Id,directorio.Id], grupo)));
        Assert.AreEqual(1,await db.MiembrosCobranza.CountAsync(m=>m.Hasta!=null));
        var recepciones = new RecepcionesPagoController(db) {ControllerContext=cobros.ControllerContext};
        var recibo = Json(await recepciones.Crear(new(Guid.NewGuid(),Guid.Empty,hoy,300000,"efectivo",null,null,GrupoId:grupo)));
        var confirmado = Json(await recepciones.Confirmar(recibo.GetProperty("id").GetGuid(),new()));
        var pagoId = confirmado.GetProperty("pagoId").GetGuid();
        var distribucion = Json(await saldos.Preview(pagoId));
        var destinos = distribucion.GetProperty("deudas").EnumerateArray().Select(d =>
            new AplicacionPagoRequest(d.GetProperty("cobranzaId").GetGuid(),d.GetProperty("aplicar").GetDecimal())).ToList();
        Json(await saldos.Aplicar(pagoId,new(Guid.NewGuid(),distribucion.GetProperty("version").GetString()!,destinos)));
        Assert.AreEqual(59500m, Json(await altas.Grupos())[0].GetProperty("saldoAFavor").GetDecimal());
        Assert.AreEqual(800000m,await db.PagosCliente.SumAsync(p=>p.Monto));
    }

    [TestMethod]
    public async Task FacturaLibreNoDuplicaYLiberaCobrosSinReingresarlos()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var cobros = Controller(db,f.User);
        var altas = new DeudasController(db) { ControllerContext = cobros.ControllerContext };
        var fc = Fixture.Document(Guid.Empty,null);
        fc.VentaId = null; fc.Origen = "libre"; fc.Ambiente = "production"; fc.Estado = "autorizado";
        fc.Numero = 42; fc.Cae = "PRUEBA";
        db.ComprobantesFiscales.Add(fc);
        await db.SaveChangesAsync();
        var hoy = FiscalRules.Hoy;
        var req = new CargaDeuda(Guid.NewGuid(),f.Cliente.Id,hoy,hoy,121,[],[new(hoy,21,"efectivo")],FacturaId:fc.Id);
        var id = Json(await altas.Guardar(req)).GetProperty("id").GetGuid();
        Assert.IsInstanceOfType(await altas.Guardar(req with { OperacionId=Guid.NewGuid() }),typeof(ConflictObjectResult));
        Json(await cobros.Confirmar(await Solicitud(cobros,f.Cliente.Id,50)));
        var deuda = await db.Cobranzas.SingleAsync(c=>c.Id==id);
        Assert.AreEqual(50m,CobranzaRules.Saldo(deuda));
        await using var tx = await db.Database.BeginTransactionAsync();
        var nc = new ComprobanteFiscal { Tipo=3, Origen="libre", Ambiente="production", ComprobanteOrigenId=fc.Id, EfectoComercial="anular_factura" };
        await Cuentas.ActualizarFactura(db,nc,default);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Assert.AreEqual(0m,CobranzaRules.Saldo(deuda));
        Assert.AreEqual(50m,await db.PagosCliente.SumAsync(p=>p.Monto));
        Assert.IsTrue(await db.ImputacionesPago.AllAsync(i=>i.RevertidaEn!=null));
        Assert.AreEqual("PRUEBA",fc.Cae);
    }

    [TestMethod]
    public async Task MigracionDeudasConservaDocumentosYAplicacionesAnteriores()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var factura = Fixture.Document(f.Venta.Id,f.Cliente.Id);
        factura.Estado = "autorizado"; factura.Numero = 14; factura.Cae = "CAE-PRUEBA"; factura.RutaPdf = "prueba.pdf";
        db.ComprobantesFiscales.Add(factura);
        f.AddPago(40m);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var migrador = db.GetService<IMigrator>();
        // Sólo la base efímera de Fixture, con datos compatibles con el esquema previo.
        await migrador.MigrateAsync("20261218193722_AnulacionIntegralVenta");
        await migrador.MigrateAsync();
        var doc = await db.ComprobantesFiscales.SingleAsync(x=>x.Id==factura.Id);
        Assert.AreEqual("CAE-PRUEBA",doc.Cae);
        Assert.AreEqual(14L,doc.Numero);
        Assert.AreEqual("prueba.pdf",doc.RutaPdf);
        Assert.AreEqual(f.Venta.Id,doc.VentaId);
        var deuda = (await Cuentas.Deudas(db,f.Cliente.Id,null)).Single();
        Assert.AreEqual(81m,CobranzaRules.Saldo(deuda));
        Assert.AreEqual("venta",CobranzaRules.Origen(deuda));
        Assert.AreEqual(f.Cliente.Id,(await db.PagosCliente.SingleAsync()).ClienteId);
    }

    [TestMethod]
    public async Task VinculoManualConservaDetalleYReemplazoMantieneDeudaUnica()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var cobros = Controller(db,f.User);
        var altas = new DeudasController(db) { ControllerContext = cobros.ControllerContext };
        var hoy = FiscalRules.Hoy;
        var carga = new CargaDeuda(Guid.NewGuid(),f.Cliente.Id,hoy,hoy,121,[],[new(hoy,20,"efectivo")],Remito:"N-42");
        var id = Json(await altas.Guardar(carga)).GetProperty("id").GetGuid();
        var correccion = carga with { Id=id, OperacionId=Guid.NewGuid(), RevisionId=carga.OperacionId, Remito="N-43", Motivo="Error de escritura" };
        Json(await altas.Guardar(correccion));
        Assert.AreEqual(2,await db.RevisionesDeuda.CountAsync());
        var fc = Fixture.Document(Guid.Empty,f.Cliente.Id);
        fc.VentaId=null; fc.Origen="libre"; fc.Ambiente="production"; fc.Estado="autorizado"; fc.Numero=123;
        db.ComprobantesFiscales.Add(fc);
        await db.SaveChangesAsync();
        Json(await altas.Guardar(correccion with { OperacionId=Guid.NewGuid(), RevisionId=correccion.OperacionId, FacturaId=fc.Id }));
        var reemplazo = Fixture.Document(Guid.Empty,f.Cliente.Id);
        reemplazo.VentaId=null; reemplazo.Origen="libre"; reemplazo.Ambiente="production"; reemplazo.Estado="autorizado";
        reemplazo.Numero=124; reemplazo.ReemplazaId=fc.Id;
        await using var tx = await db.Database.BeginTransactionAsync();
        db.ComprobantesFiscales.Add(reemplazo);
        await Cuentas.ActualizarFactura(db,reemplazo,default);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        db.ChangeTracker.Clear();
        var deuda = await db.Cobranzas.SingleAsync();
        Assert.AreEqual(reemplazo.Id,deuda.FacturaLibreId);
        Assert.AreEqual("N-43",deuda.RemitoExterno);
        Assert.AreEqual(101m,CobranzaRules.Saldo(deuda));
    }

    [TestMethod]
    public async Task MaschwitzAnulaSoloElIngresoConRecepcionYReabreLaVenta()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var c = Controller(db, f.User);
        var dia = FiscalRules.Hoy.AddDays(-1);
        var vieja = new Cobranza { ClienteId = f.Cliente.Id, RemitoExterno = "5032", FechaOperacion = dia.AddDays(-5), Fecha = dia.AddDays(10), Monto = 340000 };
        f.Venta.Total = 340000;
        f.Venta.FechaEntrega = dia.AddDays(2);
        var nueva = new Cobranza { ClienteId = f.Cliente.Id, Venta = f.Venta, Fecha = dia.AddDays(9), Monto = 340000 };
        db.AddRange(vieja, nueva);
        await db.SaveChangesAsync();
        var req = await Solicitud(c, f.Cliente.Id, 340000);
        Assert.AreEqual(vieja.Id, req.Imputaciones.Single().CobranzaId);
        var ventas = new VentaService(db, new StockService(db));
        var saldos = new SaldosClienteController(db, ventas) { ControllerContext = c.ControllerContext };
        var recepciones = new RecepcionesPagoController(db) { ControllerContext = c.ControllerContext };
        var recepcion = Json(await recepciones.Crear(new(Guid.NewGuid(), f.Cliente.Id, dia, 340000, "transferencia", null, null))).GetProperty("id").GetGuid();
        var primero = Json(await recepciones.Confirmar(recepcion, new())).GetProperty("pagoId").GetGuid();
        var propuesta = Json(await saldos.Preview(primero));
        Assert.AreEqual(vieja.Id, propuesta.GetProperty("deudas")[0].GetProperty("cobranzaId").GetGuid());
        Assert.IsTrue(propuesta.GetProperty("deudas")[1].GetProperty("sinEntregar").GetBoolean());
        Json(await saldos.Aplicar(primero, new(Guid.NewGuid(), propuesta.GetProperty("version").GetString()!, [new(nueva.Id, 340000)])));
        var segundo = (await Solicitud(c, f.Cliente.Id, 340000)) with { Fecha = dia.AddDays(1) };
        Assert.IsInstanceOfType(await c.Confirmar(segundo), typeof(ConflictObjectResult));
        Json(await c.Confirmar(segundo with { Coincidencias = [primero] }));
        var acciones = new CorreccionesPagoController(db, ventas) { ControllerContext = c.ControllerContext };
        var version = Json(await acciones.Preview(primero)).GetProperty("version").GetString()!;
        var baja = new CorregirPago(Guid.NewGuid(), version, "Ingreso duplicado", []);
        Json(await acciones.Anular(primero, baja));
        Json(await acciones.Anular(primero, baja));
        Assert.IsInstanceOfType(await acciones.Anular(primero, baja with { OperacionId = Guid.NewGuid() }), typeof(ConflictObjectResult));
        db.ChangeTracker.Clear();
        await ventas.RecalcularEstadoAsync(f.Venta.Id);
        Assert.AreEqual("debe", (await db.Ventas.SingleAsync()).Estado);
        Assert.AreEqual(1, await db.CorreccionesPago.CountAsync());
        Assert.AreEqual(primero, (await db.RecepcionesPago.SingleAsync()).PagoId);
        Assert.AreEqual(vieja.Id, (await db.ImputacionesPago.SingleAsync(i => i.RevertidaEn == null)).CobranzaId);
        Assert.IsTrue(Json(await recepciones.Detalle(recepcion)).GetProperty("pagoAnulado").GetBoolean());
        Assert.AreEqual(2, Json(await c.Pagos()).GetArrayLength());
        var traza = new TrazabilidadController(db);
        var evento = Json(await traza.Detalle(f.Cliente.Id, "correccion_pago", baja.OperacionId));
        Assert.AreEqual("anulado", evento.GetProperty("evento").GetProperty("estado").GetString());
        Assert.AreEqual(0, Json(await saldos.Listar()).GetArrayLength());
        Assert.AreEqual(340000m, Json(await saldos.Ingresos()).EnumerateArray().Single().GetProperty("monto").GetDecimal());
        Assert.IsInstanceOfType(await saldos.Preview(primero), typeof(NotFoundResult));
    }

    [TestMethod]
    public async Task RedistribucionParcialConservaIngresoYRechazaVersionAnterior()
    {
        await using var f = await Fixture.Create();
        var filas = await CrearDeudas(f);
        var c = Controller(f.Db, f.User);
        var id = Json(await c.Confirmar(await Solicitud(c, f.Cliente.Id, 100))).GetProperty("id").GetGuid();
        var acciones = new CorreccionesPagoController(f.Db, new VentaService(f.Db, new StockService(f.Db))) { ControllerContext = c.ControllerContext };
        var version = Json(await acciones.Preview(id)).GetProperty("version").GetString()!;
        var cambio = new CorregirPago(Guid.NewGuid(), version, "Reasignar", [new(filas[1].Id, 60)]);
        Json(await acciones.Redistribuir(id, cambio));
        Assert.IsInstanceOfType(await acciones.Redistribuir(id, cambio with { OperacionId = Guid.NewGuid() }), typeof(ConflictObjectResult));
        Assert.AreEqual("debe", filas[0].Venta!.Estado);
        Assert.AreEqual("cobrado_parcial", filas[1].Venta!.Estado);
        Assert.AreEqual(100m, (await f.Db.PagosCliente.SingleAsync()).Monto);
        Assert.AreEqual(60m, await f.Db.ImputacionesPago.Where(i => i.RevertidaEn == null).SumAsync(i => i.Monto));
    }

    [TestMethod]
    public async Task AvisoEnRecepcionDistingueIngresoRealYExcluyeAnulados()
    {
        await using var f = await Fixture.Create();
        var c = Controller(f.Db, f.User);
        var r = new RecepcionesPagoController(f.Db) { ControllerContext = c.ControllerContext };
        var hoy = FiscalRules.Hoy;
        async Task<Guid> Recibir(DateOnly fecha) => Json(await r.Crear(
            new(Guid.NewGuid(), f.Cliente.Id, fecha, 70, "efectivo", null, null))).GetProperty("id").GetGuid();
        var id = Json(await r.Confirmar(await Recibir(hoy.AddDays(-7)), new())).GetProperty("pagoId").GetGuid();
        var otra = await Recibir(hoy);
        Assert.IsInstanceOfType(await r.Confirmar(otra, new()), typeof(ConflictObjectResult));
        Assert.AreEqual(0, Json(await c.Coincidencias(f.Cliente.Id, null, 70, hoy.AddDays(1), "efectivo")).GetArrayLength());
        Assert.AreEqual(0, Json(await c.Coincidencias(f.Cliente.Id, null, 70, hoy, "transferencia")).GetArrayLength());
        Json(await r.Confirmar(otra, new(Coincidencias: [id])));
        Assert.IsTrue(await f.Db.PagosCliente.AnyAsync(p => p.DuplicadoConfirmado));
        var acciones = new CorreccionesPagoController(f.Db, new VentaService(f.Db, new StockService(f.Db))) { ControllerContext = c.ControllerContext };
        var version = Json(await acciones.Preview(id)).GetProperty("version").GetString()!;
        var req = new CorregirPago(Guid.NewGuid(), version, " ", []);
        Assert.IsInstanceOfType(await acciones.Anular(id, req), typeof(BadRequestObjectResult));
        Json(await acciones.Anular(id, req with { Motivo = "Duplicado" }));
        Assert.AreEqual(1, Json(await c.Coincidencias(f.Cliente.Id, null, 70, hoy, "efectivo")).GetArrayLength());
    }

    [TestMethod]
    public void PermisosDeCorreccionIncluyenSoloAdministradorYGestor()
    {
        var atributo = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)Attribute.GetCustomAttribute(
            typeof(CorreccionesPagoController), typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute))!;
        CollectionAssert.AreEquivalent(new[] { "admin", "gestor" }, atributo.Roles!.Split(','));
    }

    private static List<Cobranza> Deudas() => Enumerable.Range(1, 3).Select(n => new Cobranza {
        Fecha = new DateOnly(2026, 11, n), Monto = n * 100
    }).ToList();

    [TestMethod]
    public void DistribuyePorOperacionYPermitePriorizarFila()
    {
        var deudas = Deudas();
        deudas[0].Venta = new() { NroRemito = "00002-00000001", NroFactura = "00001-00000006" };
        var propuesta = CobranzaRules.Proponer(deudas.AsEnumerable().Reverse(), 350, null);
        Assert.AreEqual("00002-00000001", propuesta[0].NroRemito);
        Assert.AreEqual("00001-00000006", propuesta[0].NroFactura);
        Assert.IsNull(propuesta[1].NroFactura);
        CollectionAssert.AreEqual(new decimal[] { 100, 200, 50 }, propuesta.Select(p => p.Aplicar).ToArray());
        var fila = CobranzaRules.Proponer(deudas, 350, deudas[2].Id);
        Assert.AreEqual(deudas[2].Id, fila[0].CobranzaId);
        CollectionAssert.AreEqual(new decimal[] { 300, 50, 0 }, fila.Select(p => p.Aplicar).ToArray());
        deudas[0].Imputaciones.Add(new() { Monto = 25 });
        Assert.AreEqual(75m, CobranzaRules.Proponer(deudas, 75, null)[0].Aplicar);
    }

    [TestMethod]
    public void MismoVencimientoPriorizaAntiguedadAntesDelIdentificador()
    {
        var antigua = new Cobranza {
            Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
            Fecha = new(2026, 12, 11), FechaCreacion = new(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc), Monto = 750
        };
        var reciente = new Cobranza {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Fecha = antigua.Fecha, FechaCreacion = antigua.FechaCreacion.AddHours(1), Monto = 89749.50m
        };
        foreach (var deudas in new[] { new[] { reciente, antigua }, new[] { antigua, reciente } }) {
            var propuesta = CobranzaRules.Proponer(deudas, 850, null);
            CollectionAssert.AreEqual(new[] { antigua.Id, reciente.Id }, propuesta.Select(p => p.CobranzaId).ToArray());
            CollectionAssert.AreEqual(new[] { 750m, 100m }, propuesta.Select(p => p.Aplicar).ToArray());
        }
    }

    [TestMethod]
    public void ValidaDistribucionManualYRechazaExcesos()
    {
        var deudas = Deudas();
        CobranzaRules.ValidarAplicaciones(deudas, 150, [new(deudas[1].Id, 150)]);
        Assert.ThrowsException<FiscalException>(() => CobranzaRules.Proponer(deudas, 600.01m, null));
        Assert.ThrowsException<FiscalException>(() => CobranzaRules.Proponer(deudas, 0, null));
        Assert.ThrowsException<FiscalException>(() => CobranzaRules.Proponer(deudas, 0.001m, null));
        Assert.ThrowsException<FiscalException>(() => CobranzaRules.ValidarAplicaciones(deudas, 101, [new(deudas[0].Id, 101)]));
        Assert.ThrowsException<FiscalException>(() => CobranzaRules.ValidarAplicaciones(deudas, 100, [new(Guid.NewGuid(), 100)]));
        Assert.ThrowsException<FiscalException>(() => CobranzaRules.ValidarAplicaciones(deudas, 100, [new(deudas[0].Id, 50), new(deudas[0].Id, 50)]));
        deudas[0].Estado = "cancelado";
        Assert.AreEqual(0m, CobranzaRules.Saldo(deudas[0]));
    }

    [TestMethod]
    public void EntregaAceptaHoraOpcionalExactaORangoDelMismoDia()
    {
        var fecha = new DateOnly(2026, 11, 26);
        Assert.IsTrue(CobranzaRules.HorarioValido(fecha, null, null));
        Assert.IsTrue(CobranzaRules.HorarioValido(fecha, new(9, 0), null));
        Assert.IsTrue(CobranzaRules.HorarioValido(fecha, new(9, 0), new(18, 0)));
        Assert.IsFalse(CobranzaRules.HorarioValido(fecha, new(18, 0), new(9, 0)));
        Assert.IsFalse(CobranzaRules.HorarioValido(fecha, null, new(9, 0)));
        Assert.IsFalse(CobranzaRules.HorarioValido(default, null, null));
    }

    private static CobranzasController Controller(KimarDbContext db, Guid user) => new(db, new VentaService(db, new StockService(db))) {
        ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim("rol", "admin")], "test")) } }
    };
    private static JsonElement Json(IActionResult result) => JsonSerializer.SerializeToElement(((OkObjectResult)result).Value, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

    private static async Task<List<Cobranza>> CrearDeudas(Fixture f)
    {
        var deudas = Deudas();
        foreach (var c in deudas) {
            c.ClienteId = f.Cliente.Id;
            c.Venta = new Venta { ClienteId = f.Cliente.Id, VendedorId = f.Venta.VendedorId, FechaEntrega = c.Fecha, Total = c.Monto };
        }
        f.Db.AddRange(deudas); await f.Db.SaveChangesAsync();
        return deudas;
    }

    private static async Task<ConfirmarPagoRequest> Solicitud(CobranzasController controller, Guid cliente, decimal monto)
    {
        var preview = Json(await controller.Preview(new(cliente, monto)));
        var apps = preview.GetProperty("deudas").EnumerateArray().Where(d => d.GetProperty("aplicar").GetDecimal() > 0)
            .Select(d => new AplicacionPagoRequest(d.GetProperty("cobranzaId").GetGuid(), d.GetProperty("aplicar").GetDecimal())).ToList();
        return new(Guid.NewGuid(), cliente, FiscalRules.Hoy, monto, "transferencia", null, preview.GetProperty("version").GetString()!, apps);
    }

    [TestMethod]
    public async Task Pago350EsAtomicoIdempotenteYActualizaEstados()
    {
        await using var f = await Fixture.Create(); var deudas = await CrearDeudas(f);
        var c = Controller(f.Db, f.User); var req = await Solicitud(c, f.Cliente.Id, 350);
        var id = Json(await c.Confirmar(req)).GetProperty("id").GetGuid();
        Assert.AreEqual(id, Json(await c.Confirmar(req)).GetProperty("id").GetGuid());
        Assert.AreEqual(1, await f.Db.PagosCliente.CountAsync());
        Assert.AreEqual(3, await f.Db.ImputacionesPago.CountAsync());
        Assert.AreEqual(350m, await f.Db.ImputacionesPago.SumAsync(i => i.Monto));
        CollectionAssert.AreEqual(new[] { "pagado", "pagado", "cobrado_parcial" }, deudas.Select(d => d.Venta!.Estado).ToArray());
        Assert.AreEqual(250m, CobranzaRules.Saldo(deudas[2]));
        Assert.IsInstanceOfType(await c.Confirmar(req with { Monto = 300 }), typeof(ConflictObjectResult));
        var movimientos = (IEnumerable<CobranzaDto>)((OkObjectResult)await c.GetAll(null, f.Cliente.Id)).Value!;
        Assert.AreEqual(350m, movimientos.Where(m => m.Estado == "cobrado").Sum(m => m.Monto));
        Assert.AreEqual(250m, movimientos.Where(m => m.Estado == "pendiente").Sum(m => m.Monto));
    }

    [TestMethod]
    public async Task ConfirmacionesConcurrentesRechazanPreviewVieja()
    {
        await using var f = await Fixture.Create(); await CrearDeudas(f);
        var req = await Solicitud(Controller(f.Db, f.User), f.Cliente.Id, 350);
        async Task<IActionResult> Confirmar(Guid operacion) {
            await using var db = new KimarDbContext(f.Options);
            return await Controller(db, f.User).Confirmar(req with { OperacionId = operacion });
        }
        var results = await Task.WhenAll(Confirmar(req.OperacionId), Confirmar(Guid.NewGuid()));
        Assert.AreEqual(1, results.Count(r => r is OkObjectResult));
        Assert.AreEqual(1, results.Count(r => r is ConflictObjectResult));
        Assert.AreEqual(1, await f.Db.PagosCliente.CountAsync());
        Assert.AreEqual(350m, await f.Db.ImputacionesPago.SumAsync(i => i.Monto));
    }

    [TestMethod]
    public async Task PedidosNoPermitenClientesAjenosNiVendedorSinVinculo()
    {
        await using var f = await Fixture.Create();
        var c = new PedidosController(f.Db) { ControllerContext = Controller(f.Db, f.User).ControllerContext };
        c.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, f.User.ToString()), new Claim("rol", "vendedor")], "test"));
        var producto = new Producto { Nombre = "Prueba" }; f.Db.Add(producto); await f.Db.SaveChangesAsync();
        var req = new CreatePedidoRequest(f.Cliente.Id, f.Venta.VendedorId, FiscalRules.Hoy, null,
            [new(producto.Id, producto.Nombre, 1, 100)], FiscalRules.Hoy, new(9, 0), new(12, 0));
        Assert.IsInstanceOfType(await c.Create(req), typeof(ForbidResult));
        f.Venta.Vendedor.UsuarioId = f.User; await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await c.Create(req), typeof(ForbidResult));
        f.Cliente.VendedorId = f.Venta.VendedorId; await f.Db.SaveChangesAsync();
        Assert.IsInstanceOfType(await c.Create(req with { VendedorId = Guid.NewGuid() }), typeof(CreatedAtActionResult));
        var pedido = await f.Db.Pedidos.SingleAsync();
        Assert.AreEqual(f.Venta.VendedorId, pedido.VendedorId);
        Assert.AreEqual(new TimeOnly(9, 0), pedido.HoraEntregaDesde);
    }

    [TestMethod]
    public async Task PlazoCeroSePersisteYVentasConservanElPlazoAplicado()
    {
        await using var f = await Fixture.Create();
        var contado = new Cliente { Nombre = "Contado", DiasPlazoPago = 0 };
        f.Db.Add(contado); await f.Db.SaveChangesAsync();
        await f.Db.Entry(contado).ReloadAsync();
        Assert.AreEqual(0, contado.DiasPlazoPago);
        var producto = new Producto { Nombre = "Prueba", Unidad = "kg" }; f.Db.Add(producto); await f.Db.SaveChangesAsync();
        var controller = new VentasController(f.Db, new StockService(f.Db), new VentaService(f.Db, new StockService(f.Db)), f.Service) {
            ControllerContext = Controller(f.Db, f.User).ControllerContext
        };
        var fecha = FiscalRules.Hoy.AddDays(7);
        var request = new CreateVentaRequest(null, contado.Id, f.Venta.VendedorId, fecha, null, null,
            [new(producto.Id, producto.Nombre, 1, 100)], HoraEntregaDesde: new(10, 0));
        await controller.Create(request);
        var venta = await f.Db.Ventas.Include(v => v.Cobranzas).SingleAsync(v => v.ClienteId == contado.Id);
        Assert.AreEqual(fecha, venta.Cobranzas.Single().Fecha);
        contado.DiasPlazoPago = 30; await f.Db.SaveChangesAsync();
        Assert.AreEqual(0, venta.DiasPlazoPago);
        var edit = new UpdateVentaCompletaRequest(contado.Id, venta.VendedorId, fecha.AddDays(1), venta.NroRemito, null, null, request.Items);
        Assert.IsTrue((await new VentaService(f.Db, new StockService(f.Db)).ActualizarVentaCompletaAsync(venta.Id, edit, f.User)).Ok);
        Assert.AreEqual(fecha.AddDays(1), venta.Cobranzas.Single().Fecha);
        await controller.Create(request);
        Assert.AreEqual(30, (await f.Db.Ventas.Where(v => v.ClienteId == contado.Id && v.Id != venta.Id).SingleAsync()).DiasPlazoPago);
    }

    [TestMethod]
    public async Task AdjuntosSeAsocianAlPagoYNoALasVentas()
    {
        await using var f = await Fixture.Create(); await CrearDeudas(f);
        var c = Controller(f.Db, f.User);
        var id = Json(await c.Confirmar(await Solicitud(c, f.Cliente.Id, 350))).GetProperty("id").GetGuid();
        var adjuntos = new AdjuntosController(new AdjuntoService(f.Db, f.Configuration), f.Db) { ControllerContext = c.ControllerContext };
        var req = new CreateAdjuntoRequest("PagoCliente", id, "comprobante_pago", "pago.pdf", "application/pdf", Convert.ToBase64String("%PDF-test"u8.ToArray()));
        Assert.IsInstanceOfType(await adjuntos.Create(req), typeof(CreatedAtActionResult));
        var adjunto = await f.Db.Adjuntos.SingleAsync();
        Assert.AreEqual(id, adjunto.EntidadId);
        Assert.IsInstanceOfType(await adjuntos.GetById(adjunto.Id), typeof(OkObjectResult));
        Assert.IsInstanceOfType(await adjuntos.Create(req with { EntidadId = Guid.NewGuid() }), typeof(BadRequestObjectResult));
        Assert.IsInstanceOfType(await adjuntos.Create(req with { ContentType = "text/html" }), typeof(BadRequestObjectResult));
        Assert.IsInstanceOfType(await adjuntos.Create(req with { ContenidoBase64 = "inválido" }), typeof(BadRequestObjectResult));
        Assert.AreEqual(1, await f.Db.PagosCliente.CountAsync());
    }
}
