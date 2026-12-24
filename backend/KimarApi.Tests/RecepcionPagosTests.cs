using System.Security.Claims;
using System.Text;
using System.Text.Json;
using KimarApi.Controllers;
using KimarApi.Data;
using KimarApi.Models.Entities;
using KimarApi.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace KimarApi.Tests;
[TestClass]
public class RecepcionPagosTests
{
    private static T Como<T>(T c, Guid user, string rol = "admin") where T:ControllerBase { c.ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user.ToString()),new Claim("rol",rol),new Claim(ClaimTypes.Role,rol)],"test")) } }; return c; }
    private static RecepcionesPagoController Controller(KimarDbContext db, Guid user, string rol="admin") => Como(new RecepcionesPagoController(db),user,rol);
    private static JsonElement Json(IActionResult r) => JsonSerializer.SerializeToElement(((OkObjectResult)r).Value,new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private static NuevaRecepcion Req(Fixture f, decimal monto=200) => new(Guid.NewGuid(),f.Cliente.Id,ComisionService.Hoy,monto,"efectivo",null,null);
    [TestMethod]
    public void ConstanciaIncluyeIdentidadImporteYAnulacion() {
        var bytes=RecepcionPagoPdf.Render(new RecepcionPago { Numero=42,ClienteNombre="Cliente",ReceptorNombre="Vendedor",Monto=200,Fecha=ComisionService.Hoy,Estado="anulado",MotivoAnulacion="Error de carga" });
        var pdf=Encoding.Latin1.GetString(bytes);StringAssert.Contains(pdf,"%PDF-1.4");StringAssert.Contains(pdf,"RP-00000042");StringAssert.Contains(pdf,"Vendedor");StringAssert.Contains(pdf,"ANULADA");
    }
    [TestMethod]
    public void ConstanciaClienteExcluyeDatosInternosYConservaHoraRecepcion()
    {
        var recepcion = new RecepcionPago { Numero=43, ClienteNombre="Cliente de prueba", ReceptorNombre="Vendedor de prueba",
            Monto=1000.50m, Fecha=new DateOnly(2026,12,13), Hora=new TimeOnly(14,35),
            Creado=new DateTime(2026,12,13,20,4,0,DateTimeKind.Utc), Estado="confirmado",
            Confirmado=new DateTime(2026,12,14,12,0,0,DateTimeKind.Utc), ConfirmadorNombre="Administrador interno",
            Observaciones="Observacion privada de administracion" };
        var pdf = Encoding.Latin1.GetString(RecepcionPagoPdf.Render(recepcion));
        StringAssert.Contains(pdf, "Cliente de prueba");
        StringAssert.Contains(pdf, "Vendedor de prueba");
        StringAssert.Contains(pdf, "$ 1.000,50");
        StringAssert.Contains(pdf, "13/12/2026 · 14:35");
        Assert.IsFalse(pdf.Contains("Observacion privada"));
        Assert.IsFalse(pdf.Contains("Administrador interno"));
        Assert.IsFalse(pdf.Contains("REGISTRADO"));
        Assert.IsFalse(pdf.Contains("CONFIRMADO"));
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(pdf, "13/12/2026").Count);

        recepcion.Hora = null;
        pdf = Encoding.Latin1.GetString(RecepcionPagoPdf.Render(recepcion));
        StringAssert.Contains(pdf, "Hora no registrada");
        Assert.IsFalse(pdf.Contains("17:04"));
    }
    [TestMethod]
    public async Task AltaIdempotenteAnticipoConfirmadoUnaVez() {
        await using var f=await Fixture.Create();var c=Controller(f.Db,f.User);var req=Req(f);
        var id=Json(await c.Crear(req)).GetProperty("id").GetGuid();Assert.AreEqual(id,Json(await c.Crear(req)).GetProperty("id").GetGuid());Assert.AreEqual(0,await f.Db.PagosCliente.CountAsync());
        Assert.IsInstanceOfType(await c.Crear(req with {Monto=201}),typeof(ConflictObjectResult));
        var preview=Json(await c.Preview(id));var confirm=new ConfirmarRecepcion(preview.GetProperty("version").GetString()!,[]);
        await c.Confirmar(id,confirm);await c.Confirmar(id,confirm);
        Assert.AreEqual(1,await f.Db.PagosCliente.CountAsync());Assert.AreEqual(200m,(await f.Db.PagosCliente.SingleAsync()).Monto);Assert.AreEqual("confirmado",(await f.Db.RecepcionesPago.SingleAsync()).Estado);
        Assert.IsInstanceOfType(await c.Anular(id,new("Error")),typeof(ConflictObjectResult));
    }
    [TestMethod]
    public async Task PropiedadCarteraYAnulacion() {
        await using var f=await Fixture.Create();var c=Controller(f.Db,f.User,"vendedor");Assert.IsInstanceOfType(await c.Crear(Req(f)),typeof(ForbidResult));
        f.Venta.Vendedor.UsuarioId=f.User;f.Cliente.VendedorId=f.Venta.VendedorId;await f.Db.SaveChangesAsync();
        var id=Json(await c.Crear(Req(f))).GetProperty("id").GetGuid();var otro=Controller(f.Db,Guid.NewGuid(),"vendedor");Assert.IsInstanceOfType(await otro.Detalle(id),typeof(NotFoundResult));Assert.IsInstanceOfType(await otro.Pdf(id),typeof(NotFoundResult));
        f.Cliente.VendedorId=null;await f.Db.SaveChangesAsync();Assert.IsInstanceOfType(await c.Detalle(id),typeof(OkObjectResult));
        var admin=Controller(f.Db,f.User);await admin.Anular(id,new("Cliente incorrecto"));Assert.IsInstanceOfType(await admin.Confirmar(id,new("",[])),typeof(ConflictObjectResult));Assert.AreEqual(0,await f.Db.PagosCliente.CountAsync());
    }
    [TestMethod]
    public async Task AnticipoSeAplicaSinNuevoIngresoYPermiteAplicacionesSucesivas() {
        await using var f=await Fixture.Create();var c=Controller(f.Db,f.User);var id=Json(await c.Crear(Req(f))).GetProperty("id").GetGuid();var preview=Json(await c.Preview(id));await c.Confirmar(id,new(preview.GetProperty("version").GetString()!,[]));
        var pago=await f.Db.PagosCliente.SingleAsync();var deuda=new Cobranza { ClienteId=f.Cliente.Id,VentaId=f.Venta.Id,Monto=121,Fecha=ComisionService.Hoy };f.Db.Add(deuda);await f.Db.SaveChangesAsync();
        var saldos=Como(new SaldosClienteController(f.Db,new VentaService(f.Db,new StockService(f.Db))),f.User);
        foreach(var importe in new[]{50m,71m}) {var p=Json(await saldos.Preview(pago.Id));var req=new AplicarSaldoRequest(Guid.NewGuid(),p.GetProperty("version").GetString()!,[new(deuda.Id,importe)]);await saldos.Aplicar(pago.Id,req);await saldos.Aplicar(pago.Id,req);}
        Assert.AreEqual(1,await f.Db.PagosCliente.CountAsync());Assert.AreEqual(2,await f.Db.ImputacionesPago.CountAsync());Assert.AreEqual(79m,pago.Monto-pago.Imputaciones.Sum(i=>i.Monto));Assert.AreEqual("pagado",f.Venta.Estado);
    }
    [TestMethod]
    public async Task DistribucionDePagoRecibidoPriorizaDeudaAntiguaConIgualVencimiento()
    {
        await using var f = await Fixture.Create();
        var recepciones = Controller(f.Db, f.User);
        var recepcionId = Json(await recepciones.Crear(Req(f, 850))).GetProperty("id").GetGuid();
        await recepciones.Confirmar(recepcionId, new());
        var pago = await f.Db.PagosCliente.SingleAsync();
        var antigua = new Cobranza {
            Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"), ClienteId = f.Cliente.Id, VentaId = f.Venta.Id,
            Fecha = new(2026, 12, 11), FechaCreacion = new(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc), Monto = 750
        };
        var reciente = new Cobranza {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"), ClienteId = f.Cliente.Id,
            Venta = new Venta { ClienteId = f.Cliente.Id, VendedorId = f.Venta.VendedorId,
                FechaEntrega = antigua.Fecha, Total = 89749.50m, NroFactura = "00001-00000013" },
            Fecha = antigua.Fecha, FechaCreacion = antigua.FechaCreacion.AddHours(1), Monto = 89749.50m
        };
        f.Venta.FechaEntrega = antigua.Fecha; f.Venta.Total = 750; f.Venta.NroFactura = "00001-00000012";
        f.Db.AddRange(reciente, antigua); await f.Db.SaveChangesAsync();
        var saldos = Como(new SaldosClienteController(f.Db, new VentaService(f.Db, new StockService(f.Db))), f.User);
        var preview = Json(await saldos.Preview(pago.Id));
        var filas = preview.GetProperty("deudas").EnumerateArray().ToArray();
        CollectionAssert.AreEqual(new[] { antigua.Id, reciente.Id }, filas.Select(d => d.GetProperty("cobranzaId").GetGuid()).ToArray());
        CollectionAssert.AreEqual(new[] { 750m, 100m }, filas.Select(d => d.GetProperty("aplicar").GetDecimal()).ToArray());
        Assert.AreEqual("00001-00000012", filas[0].GetProperty("nroFactura").GetString());
        await saldos.Aplicar(pago.Id, new(Guid.NewGuid(), preview.GetProperty("version").GetString()!,
            filas.Select(d => new AplicacionPagoRequest(d.GetProperty("cobranzaId").GetGuid(), d.GetProperty("aplicar").GetDecimal())).ToList()));
        Assert.AreEqual(0m, CobranzaRules.Saldo(antigua));
        Assert.AreEqual(89649.50m, CobranzaRules.Saldo(reciente));
        Assert.AreEqual(1, await f.Db.PagosCliente.CountAsync());
        Assert.AreEqual(850m, await f.Db.ImputacionesPago.SumAsync(i => i.Monto));
    }

    [TestMethod]
    public async Task ConfirmacionConcurrenteNoDuplicaPago() {
        await using var f=await Fixture.Create();var c=Controller(f.Db,f.User);var id=Json(await c.Crear(Req(f))).GetProperty("id").GetGuid();var p=Json(await c.Preview(id));var req=new ConfirmarRecepcion(p.GetProperty("version").GetString()!,[]);
        async Task<IActionResult> Run(){await using var db=new KimarDbContext(f.Options);return await Controller(db,f.User).Confirmar(id,req);}
        var results=await Task.WhenAll(Run(),Run());Assert.IsTrue(results.All(r=>r is OkObjectResult));Assert.AreEqual(1,await f.Db.PagosCliente.CountAsync());
    }
    [TestMethod]
    public async Task TotalesAbarcanTodasLasPaginas() {
        await using var f=await Fixture.Create();var c=Controller(f.Db,f.User);for(var i=0;i<31;i++)await c.Crear(Req(f,10));
        var p=Json(await c.Listar());Assert.AreEqual(31,p.GetProperty("total").GetInt32());Assert.AreEqual(30,p.GetProperty("items").GetArrayLength());Assert.AreEqual(310m,p.GetProperty("importe").GetDecimal());
    }
    [TestMethod]
    public async Task MultiplesFotosHoraYCompatibilidad() {
        await using var f = await Fixture.Create(); var c = Controller(f.Db, f.User);
        var foto = new RecepcionFoto("image/png", Convert.ToBase64String(new byte[] {137,80,78,71,13,10,26,10,0}));
        var pdf = new RecepcionFoto("application/pdf", Convert.ToBase64String("%PDF-1.4\n%%EOF"u8));
        Assert.IsInstanceOfType(await c.Crear(Req(f) with { Archivos = [foto with { ContentType = "application/pdf" }] }), typeof(BadRequestObjectResult));
        var req = Req(f) with { Hora = new TimeOnly(14,35), Archivos = [foto, pdf] };
        var id = Json(await c.Crear(req)).GetProperty("id").GetGuid();
        await c.Crear(req);
        Assert.AreEqual(2, await f.Db.RecepcionPagoArchivos.CountAsync());
        Assert.AreEqual(new TimeOnly(14,35), (await f.Db.RecepcionesPago.SingleAsync()).Hora);
        var lista = Json(await c.Archivos(id)); Assert.AreEqual(2, lista.GetArrayLength());
        var guardado = Json(await c.Archivo(id, lista[1].GetProperty("id").GetGuid()));
        Assert.AreEqual(pdf.ContenidoBase64, guardado.GetProperty("contenidoBase64").GetString());
        Assert.AreEqual(pdf.ContentType, guardado.GetProperty("contentType").GetString());
        var archivoId = lista[0].GetProperty("id").GetGuid();
        Assert.IsInstanceOfType(await c.Archivo(id, archivoId), typeof(OkObjectResult));
        Assert.IsInstanceOfType(await Controller(f.Db, Guid.NewGuid(), "vendedor").Archivo(id, archivoId), typeof(NotFoundResult));
        Assert.IsInstanceOfType(await c.Archivo(Guid.NewGuid(), archivoId), typeof(NotFoundResult));
        Assert.IsInstanceOfType(await c.Crear(Req(f) with { Archivos = Enumerable.Repeat(foto,11).ToList() }), typeof(BadRequestObjectResult));
        var legacy = new RecepcionPago { Numero = 999, OperacionId = Guid.NewGuid(), ClienteId = f.Cliente.Id, ReceptorId = f.User, Fecha = ComisionService.Hoy, Foto = Convert.FromBase64String(foto.ContenidoBase64), FotoContentType = foto.ContentType };
        f.Db.Add(legacy); await f.Db.SaveChangesAsync();
        Assert.AreEqual(1, Json(await c.Archivos(legacy.Id)).GetArrayLength());
        Assert.IsInstanceOfType(await c.Archivo(legacy.Id, legacy.Id), typeof(OkObjectResult));
        Assert.IsNull(legacy.Hora);
    }    [TestMethod]
    public async Task ConfirmarIngresoNoDistribuyeAunqueExistaDeuda() {
        await using var f = await Fixture.Create();
        f.Db.Add(new Cobranza { ClienteId=f.Cliente.Id, VentaId=f.Venta.Id, Monto=121, Fecha=ComisionService.Hoy });
        await f.Db.SaveChangesAsync(); var c=Controller(f.Db,f.User);
        var id=Json(await c.Crear(Req(f))).GetProperty("id").GetGuid();
        await c.Confirmar(id,new()); await c.Confirmar(id,new());
        Assert.AreEqual(1,await f.Db.PagosCliente.CountAsync());
        Assert.AreEqual(0,await f.Db.ImputacionesPago.CountAsync());
        Assert.AreEqual("confirmado",(await f.Db.RecepcionesPago.SingleAsync()).Estado);
    }
    [TestMethod]
    public async Task ReceptorPuedeAnularSoloPropiosSinConfirmar() {
        await using var f=await Fixture.Create(); var gestion=Controller(f.Db,f.User);
        var id=Json(await gestion.Crear(Req(f))).GetProperty("id").GetGuid();
        Assert.IsInstanceOfType(await Controller(f.Db,Guid.NewGuid(),"vendedor").Anular(id,new("Error")),typeof(NotFoundResult));
        var receptor=Controller(f.Db,f.User,"vendedor");
        Assert.IsInstanceOfType(await receptor.Anular(id,new(" ")),typeof(BadRequestObjectResult));
        Assert.IsInstanceOfType(await receptor.Anular(id,new("Importe equivocado")),typeof(OkObjectResult));
        Assert.AreEqual("Importe equivocado",(await f.Db.RecepcionesPago.SingleAsync()).MotivoAnulacion);
    }    [TestMethod]
    public async Task AdministracionDescargaConstanciaAjenaSinCambiarReceptor() {
        await using var f=await Fixture.Create(); var c=Controller(f.Db,f.User);
        var id=Json(await c.Crear(Req(f))).GetProperty("id").GetGuid();
        foreach(var rol in new[]{"admin","gestor"}) {
            var result=await Controller(f.Db,Guid.NewGuid(),rol).Pdf(id);
            Assert.IsInstanceOfType(result,typeof(FileContentResult));
            StringAssert.Contains(Encoding.Latin1.GetString(((FileContentResult)result).FileContents),"Tester");
        }
        foreach(var rol in new[]{"vendedor","encargado"})
            Assert.IsInstanceOfType(await Controller(f.Db,Guid.NewGuid(),rol).Pdf(id),typeof(NotFoundResult));
        Assert.AreEqual(f.User,(await f.Db.RecepcionesPago.SingleAsync()).ReceptorId);
    }}
