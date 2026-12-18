using System.Security.Claims;
using KimarApi.Controllers;
using KimarApi.Data;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class FacturasLibresTests
{
    [TestMethod]
    public async Task MigrationPreservesSaleOriginIncludingTechnicalDrafts()
    {
        await using var f = await Fixture.Create();
        var c = Fixture.Document(f.Venta.Id, f.Cliente.Id);
        c.Estado = "borrador"; c.VentaId = null;
        f.Db.Add(c); await f.Db.SaveChangesAsync();
        var migrations = f.Db.Database.GetMigrations().ToArray();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync(migrations.TakeWhile(m => !m.EndsWith("_AddFacturasLibres")).Last());
        await migrator.MigrateAsync("20261216223000_OrdenCatalogoDiciembre");
        await f.Db.Entry(c).ReloadAsync();
        Assert.AreEqual("venta", c.Origen); Assert.AreEqual("PES", c.Moneda);
        Assert.IsNull(c.ConfirmadoEn); Assert.IsNull(c.VentaId);
    }

    [TestMethod]
    public async Task ConcurrentConfirmationAndReplayCreateOnlyOneRequest()
    {
        await using var f = await Fixture.Create();
        var revision = await f.Service.PreviewLibreAsync(Request(), f.User, default);
        var req = new ConfirmarLibreRequest(revision.Id, Guid.NewGuid());
        async Task TryConfirm()
        {
            await using var db = new KimarDbContext(f.Options);
            try { await new FacturacionService(db, f.Config).ConfirmarLibreAsync(req, f.User, default); }
            catch (FiscalException) { /* Busy lock: the same operation is retried below. */ }
        }
        await Task.WhenAll(TryConfirm(), TryConfirm());
        await using var verify = new KimarDbContext(f.Options);
        var result = await new FacturacionService(verify, f.Config).ConfirmarLibreAsync(req, f.User, default);
        Assert.AreEqual(revision.Id, result.Id);
        Assert.AreEqual(1, await verify.ComprobantesFiscales.CountAsync(c => c.ConfirmadoEn != null && c.Origen == "libre"));
        Assert.AreEqual(1, await verify.IntentosFiscales.CountAsync(c => c.ComprobanteFiscalId == result.Id && c.Resultado == "confirmacion"));
    }

    private static PreviewLibreRequest Request(Guid? cliente = null) => new(cliente,
        new("Receptor manual", "20123456786", 1, "Domicilio manual"), FiscalRules.Hoy,
        [new(null, "Producto libre", "unidad", 2, 100)], "Observación histórica");

    [TestMethod]
    public void RoundingDistributesTaxCentsAndRejectsInvalidItems()
    {
        foreach (var price in new[] { .01m, .03m, .07m, 1.01m, 9.99m })
        {
            var items = FacturacionService.CalculateLibreItems(Enumerable.Range(0, 200)
                .Select(_ => new ItemLibreRequest(null, "Detalle", "kg", 1, price)).ToList());
            Assert.AreEqual(FiscalRules.Money(items.Sum(i => i.Neto) * .21m), items.Sum(i => i.Iva));
            Assert.IsTrue(items.All(i => i.Iva >= 0));
        }
        Assert.ThrowsException<FiscalException>(() => FacturacionService.CalculateLibreItems([]));
        Assert.ThrowsException<FiscalException>(() => FacturacionService.CalculateLibreItems([new(null, "", "kg", 1, 1)]));
        Assert.ThrowsException<FiscalException>(() => FacturacionService.CalculateLibreItems([new(null, "Ítem", "kg", 1.001m, 1)]));
    }

    [TestMethod]
    public async Task ManualInvoicePersistsStructuredDataAndRecoversLostResponseWithoutCommercialEffects()
    {
        await using var f = await Fixture.Create();
        var revision = await f.Service.PreviewLibreAsync(Request(), f.User, default);
        Assert.IsNull(revision.ClienteId); Assert.IsNull(revision.VentaId);
        var fake = new FakeArca { LoseResponse = true };
        await f.Processor(fake).ProcessAsync(revision.Id, default);
        Assert.AreEqual(0, fake.Emissions);
        var confirmation = new ConfirmarLibreRequest(revision.Id, Guid.NewGuid());
        var c = await f.Service.ConfirmarLibreAsync(confirmation, f.User, default);
        Assert.AreEqual(c.Id, (await f.Service.ConfirmarLibreAsync(confirmation, f.User, default)).Id);
        await f.Processor(fake).ProcessAsync(c.Id, default);
        Assert.AreEqual("desconocido", c.Estado);
        c.ProximoIntento = DateTime.UtcNow.AddSeconds(-1); await f.Db.SaveChangesAsync();
        await f.Processor(fake).ProcessAsync(c.Id, default);
        Assert.AreEqual("autorizado", c.Estado); Assert.AreEqual(1, fake.Emissions);
        Assert.IsNotNull(c.RutaPdf);
        var row = await f.Db.RenglonesFiscalesLibres.SingleAsync(r => r.ComprobanteFiscalId == c.Id);
        Assert.AreEqual(242m, row.Total); Assert.AreEqual("Receptor manual", c.ReceptorRazonSocial);
        Assert.AreEqual("20123456786", c.ReceptorCuit); Assert.AreEqual("PES", c.Moneda);
        Assert.AreEqual(1, await f.Db.Ventas.CountAsync()); Assert.IsNull(f.Venta.NroFactura);
        Assert.AreEqual(0, await f.Db.MovimientosStock.CountAsync()); Assert.AreEqual(0, await f.Db.Cobranzas.CountAsync());
        Assert.AreEqual(0, await f.Db.ComisionDetalles.CountAsync()); Assert.AreEqual(0m, f.Venta.CreditoAplicado);
        c.RutaPdf = null; await f.Db.SaveChangesAsync(); await f.Processor(fake).ProcessAsync(c.Id, default);
        Assert.AreEqual(1, fake.Emissions); Assert.IsNotNull(c.RutaPdf);
    }

    [TestMethod]
    public async Task CatalogReferencesAndManualOverridesSurviveCatalogChanges()
    {
        await using var f = await Fixture.Create();
        var p = new Producto { Nombre = "Catálogo", Unidad = "kg", PrecioKg = 50 };
        f.Db.Add(p); await f.Db.SaveChangesAsync();
        var req = Request(f.Cliente.Id) with { Items = [new(p.Id, "Descripción editada", "caja", 3, 200), new(null, "Libre", "unidad", 1, 40)] };
        var revision = await f.Service.PreviewLibreAsync(req, f.User, default);
        var c = await f.Service.ConfirmarLibreAsync(new(revision.Id, Guid.NewGuid()), f.User, default);
        Assert.AreEqual("Catálogo", p.Nombre); Assert.AreEqual(50m, p.PrecioKg);
        p.Nombre = "Otro nombre"; p.PrecioKg = 80; f.Cliente.Nombre = "Otro cliente"; await f.Db.SaveChangesAsync();
        await using var read = new KimarDbContext(f.Options);
        var saved = await read.ComprobantesFiscales.Include(x => x.RenglonesLibres).SingleAsync(x => x.Id == c.Id);
        Assert.AreEqual(f.Cliente.Id, saved.ClienteId); Assert.AreEqual("Receptor manual", saved.ReceptorRazonSocial);
        var row = saved.RenglonesLibres.Single(r => r.ProductoId == p.Id);
        Assert.AreEqual("Descripción editada", row.Descripcion); Assert.AreEqual("caja", row.Unidad); Assert.AreEqual(200m, row.Precio);
        Assert.AreEqual(2, saved.RenglonesLibres.Count);
    }

    [TestMethod]
    public async Task RejectedInvoiceCanBeRevisedWithAuditAndStaleReviewIsRejected()
    {
        await using var f = await Fixture.Create();
        var c = await f.Service.PreviewLibreAsync(Request(), f.User, default);
        await f.Service.ConfirmarLibreAsync(new(c.Id, Guid.NewGuid()), f.User, default);
        await f.Processor(new FakeArca { Reject = true }).ProcessAsync(c.Id, default);
        var req = Request() with { ComprobanteId = c.Id, Accion = "corregir", Items = [new(null, "Corregido", "kg", 5, 50)] };
        var first = await f.Service.PreviewLibreAsync(req, f.User, default);
        var stale = await f.Service.PreviewLibreAsync(req, f.User, default);
        var confirm = new ConfirmarLibreRequest(first.Id, Guid.NewGuid());
        var corrected = await f.Service.ConfirmarLibreAsync(confirm, f.User, default);
        Assert.AreEqual(c.Id, corrected.Id); Assert.AreEqual(302.5m, corrected.Total);
        Assert.AreEqual(c.Id, (await f.Service.ConfirmarLibreAsync(confirm, f.User, default)).Id);
        Assert.AreEqual(1, await f.Db.RenglonesFiscalesLibres.CountAsync(r => r.ComprobanteFiscalId == c.Id));
        var audit = await f.Db.IntentosFiscales.SingleAsync(i => i.ComprobanteFiscalId == c.Id && i.Resultado == "correccion");
        StringAssert.Contains(audit.Detalle!, "Producto libre");
        await Assert.ThrowsExceptionAsync<FiscalException>(() => f.Service.ConfirmarLibreAsync(new(stale.Id, Guid.NewGuid()), f.User, default));
        await f.Processor(new FakeArca()).ProcessAsync(c.Id, default);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => f.Service.PreviewLibreAsync(req, f.User, default));
    }

    [TestMethod]
    public async Task CreditAndReplacementKeepOriginalIssuerAndHaveNoCommercialEffects()
    {
        await using var f = await Fixture.Create();
        var c = await f.Service.PreviewLibreAsync(Request(), f.User, default);
        await f.Service.ConfirmarLibreAsync(new(c.Id, Guid.NewGuid()), f.User, default);
        var fake = new FakeArca(); await f.Processor(fake).ProcessAsync(c.Id, default);
        f.Configuration["ARCA_ENVIRONMENT"] = "production";
        var nc = await f.Service.CrearNcAsync(c.Id, new("Corregir", "correccion_fiscal"), f.User, default);
        Assert.AreEqual(nc.Id, (await f.Service.CrearNcAsync(c.Id, new("Corregir", "correccion_fiscal"), f.User, default)).Id);
        Assert.AreEqual("libre", nc.Origen); Assert.AreEqual(c.Total, nc.Total);
        await f.Processor(fake).ProcessAsync(nc.Id, default);
        var req = Request() with { ComprobanteId = c.Id, Accion = "reemplazar", Items = [new(null, "Reemplazo", "kg", 1, 75)] };
        var rev = await f.Service.PreviewLibreAsync(req, f.User, default);
        var replacement = await f.Service.ConfirmarLibreAsync(new(rev.Id, Guid.NewGuid()), f.User, default);
        Assert.AreEqual(c.Id, replacement.ReemplazaId); Assert.AreEqual("sas", replacement.EmisorId);
        Assert.AreEqual(90.75m, replacement.Total);
        await f.Processor(new FakeArca { LastNumber = 1 }).ProcessAsync(replacement.Id, default);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => f.Service.PreviewLibreAsync(req, f.User, default));
        Assert.AreEqual(0m, f.Venta.CreditoAplicado); Assert.AreEqual(0, await f.Db.MovimientosStock.CountAsync());
        Assert.AreEqual(242m, c.Total); Assert.IsNull(replacement.VentaId);
    }

    [TestMethod]
    public async Task UncertainInvoiceCannotBeEditedAndReviewsCannotBeUsedByAnotherUserOrAsSaleDrafts()
    {
        await using var f = await Fixture.Create();
        var c = await f.Service.PreviewLibreAsync(Request(), f.User, default);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => f.Service.ConfirmarLibreAsync(new(c.Id, Guid.NewGuid()), Guid.NewGuid(), default));
        await f.Service.ConfirmarLibreAsync(new(c.Id, Guid.NewGuid()), f.User, default);
        await f.Processor(new FakeArca { LoseResponse = true }).ProcessAsync(c.Id, default);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => f.Service.PreviewLibreAsync(Request() with { ComprobanteId = c.Id, Accion = "corregir" }, f.User, default));
    }

    [TestMethod]
    public async Task ListingIncludesConfirmedFreeInvoicesAndExcludesTechnicalReviews()
    {
        await using var f = await Fixture.Create();
        await f.Service.PreviewLibreAsync(Request(), f.User, default);
        var c = await f.Service.PreviewLibreAsync(Request(), f.User, default);
        await f.Service.ConfirmarLibreAsync(new(c.Id, Guid.NewGuid()), f.User, default);
        var controller = new FacturacionController(f.Db, f.Service, f.Config) { ControllerContext = new ControllerContext {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, f.User.ToString())], "test")) }
        }};
        var result = (OkObjectResult)await controller.Listar(null, null, origen: "libre", receptor: "20-12345678-6");
        using var json = System.Text.Json.JsonDocument.Parse(FiscalRules.Serialize(result.Value));
        Assert.AreEqual(1, json.RootElement.GetProperty("total").GetInt32());
        Assert.AreEqual(c.Id, json.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());
        var permission = (AuthorizeAttribute)Attribute.GetCustomAttribute(typeof(FacturacionController), typeof(AuthorizeAttribute))!;
        Assert.AreEqual("admin,gestor", permission.Roles);
    }
}
