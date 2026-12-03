using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KimarApi.Controllers;
using KimarApi.Data;
using KimarApi.Models.DTOs;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class ConfiguracionFiscalTests
{
    private static void PrepareSas(Fixture f)
    {
        const string prefix = "Facturacion:Emisores:sas:";
        f.Configuration[prefix + "Cuit"] = "30712345671";
        f.Configuration[prefix + "RazonSocial"] = "SAS de prueba";
        f.Configuration[prefix + "Domicilio"] = "Calle SAS 1";
        f.Configuration[prefix + "IngresosBrutos"] = "123";
        f.Configuration[prefix + "InicioActividades"] = "2026-01-01";
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=SasOfflineTest", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        foreach (var ambiente in new[] { "homologation", "production" })
        {
            f.Configuration[prefix + ambiente + ":PuntoVenta"] = ambiente == "production" ? "4" : "2";
            f.Configuration[prefix + ambiente + ":CertificadoPem"] = cert.ExportCertificatePem();
            f.Configuration[prefix + ambiente + ":ClavePrivadaPem"] = rsa.ExportPkcs8PrivateKeyPem();
        }
        f.Config = new(f.Configuration, f.Db);
    }

    private static CambiarConfiguracionFiscalRequest Production(Guid version = default, bool confirm = true) =>
        new("production", version, "30712345671", 4, confirm);

    [TestMethod]
    public async Task SelectionPersistsAcrossScopesAndChangesOnlyNewInvoices()
    {
        await using var f = await Fixture.Create(); PrepareSas(f);
        var old = await f.Service.PreviewLibreAsync(new(null, new("Cliente", "20123456786", 1, "Domicilio"),
            FiscalRules.Hoy, [new(null, "Ítem", "kg", 1, 100)]), f.User, default);
        await f.Service.ConfirmarLibreAsync(new(old.Id, Guid.NewGuid()), f.User, default);
        var fake = new FakeArca();
        var svc = new ConfiguracionFiscalService(f.Db, f.Config, fake);
        Assert.AreEqual("sas", svc.Obtener().EmisorId);
        var state = await svc.CambiarAsync(Production(), f.User, default);
        Assert.AreEqual("production", state.Ambiente); Assert.AreEqual("sas", state.EmisorId);
        Assert.AreNotEqual(Guid.Empty, state.Version); Assert.AreEqual(0, fake.Emissions);
        await using var freshDb = new KimarDbContext(f.Options);
        var freshConfig = new FiscalConfig(f.Configuration, freshDb);
        Assert.AreEqual("sas", freshConfig.EmisorActivo); Assert.AreEqual("production", freshConfig.Ambiente);
        var service = new FacturacionService(freshDb, freshConfig);
        var revision = await service.PreviewLibreAsync(new(null, new("Cliente", "20123456786", 1, "Domicilio"),
            FiscalRules.Hoy, [new(null, "Ítem", "kg", 1, 100)]), f.User, default);
        Assert.AreEqual("sas", revision.EmisorId); Assert.AreEqual("production", revision.Ambiente); Assert.AreEqual(4, revision.PuntoVenta);
        await f.Processor(fake).ProcessAsync(old.Id, default);
        Assert.AreEqual("sas", old.EmisorId); Assert.AreEqual("homologation", old.Ambiente); Assert.AreEqual("autorizado", old.Estado);
        var history = await f.Db.CambiosConfiguracionFiscal.SingleAsync();
        Assert.AreEqual(f.User, history.UsuarioId); Assert.AreEqual("sas", history.EmisorAnterior); Assert.AreEqual("sas", history.EmisorNuevo);
        var nc = await f.Service.CrearNcAsync(old.Id, new("Corrección", "correccion_fiscal"), f.User, default);
        Assert.AreEqual("sas", nc.EmisorId); Assert.AreEqual("homologation", nc.Ambiente);
        var back = await svc.CambiarAsync(new("homologation", state.Version, "30712345671", 2), f.User, default);
        Assert.AreEqual("homologation", back.Ambiente);
        await freshDb.Entry(revision).ReloadAsync(); Assert.AreEqual("production", revision.Ambiente);
    }

    [TestMethod]
    public async Task MissingAcknowledgmentInvalidTargetAndOfflineArcaLeaveStateUntouched()
    {
        await using var f = await Fixture.Create(); PrepareSas(f);
        var fake = new FakeArca();
        var svc = new ConfiguracionFiscalService(f.Db, f.Config, fake);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => svc.CambiarAsync(Production(confirm: false), f.User, default));
        await Assert.ThrowsExceptionAsync<FiscalException>(() => svc.CambiarAsync(Production() with { PuntoVentaConfirmado = 1 }, f.User, default));
        await Assert.ThrowsExceptionAsync<FiscalException>(() => svc.CambiarAsync(Production() with { Ambiente = "invalid" }, f.User, default));
        f.Configuration["Facturacion:Emisores:sas:production:ClavePrivadaPem"] = "invalid-private-key";
        await Assert.ThrowsExceptionAsync<FiscalException>(() => svc.CambiarAsync(Production(), f.User, default));
        Assert.AreEqual(0, await f.Db.ConfiguracionFiscal.CountAsync());
        PrepareSas(f);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => new ConfiguracionFiscalService(f.Db, f.Config, new FakeArca { Offline = true }).CambiarAsync(Production(), f.User, default));
        Assert.AreEqual(0, await f.Db.ConfiguracionFiscal.CountAsync()); Assert.AreEqual(0, await f.Db.CambiosConfiguracionFiscal.CountAsync());
        Assert.AreEqual("homologation", f.Config.Ambiente);
    }

    [TestMethod]
    public async Task StaleAdminAndOldPreviewCannotConfirmAfterSwitch()
    {
        await using var f = await Fixture.Create(); PrepareSas(f);
        var revision = await f.Service.PreviewLibreAsync(new(null, new("Cliente", "20123456786", 1, "Domicilio"),
            FiscalRules.Hoy, [new(null, "Ítem", "kg", 1, 100)]), f.User, default);
        var svc = new ConfiguracionFiscalService(f.Db, f.Config, new FakeArca());
        await svc.CambiarAsync(Production(), f.User, default);
        await Assert.ThrowsExceptionAsync<FiscalException>(() => svc.CambiarAsync(Production(), f.User, default));
        await Assert.ThrowsExceptionAsync<FiscalException>(() => f.Service.ConfirmarLibreAsync(new(revision.Id, Guid.NewGuid()), f.User, default));
        Assert.AreEqual(1, await f.Db.CambiosConfiguracionFiscal.CountAsync());
    }

    [TestMethod]
    public async Task PublicSettingsContainNoCredentialsAndEndpointIsAdminOnly()
    {
        await using var f = await Fixture.Create(); PrepareSas(f);
        var svc = new ConfiguracionFiscalService(f.Db, f.Config, new FakeArca());
        var result = svc.Obtener();
        Assert.AreEqual(2, result.Perfiles.Count);
        Assert.IsTrue(result.Perfiles.All(p => p.EmisorId == "sas"));
        Assert.IsNull(result.Perfiles.Single(p => p.EmisorId == "sas" && p.Ambiente == "production").Error);
        var json = FiscalRules.Serialize(result);
        Assert.IsFalse(json.Contains("BEGIN")); Assert.IsFalse(json.Contains("ClavePrivada"));
        Assert.IsFalse(json.Contains(f.Configuration["Facturacion:Emisores:sas:production:ClavePrivadaPem"]!));
        var authorization = (AuthorizeAttribute)Attribute.GetCustomAttribute(typeof(ConfiguracionFiscalController), typeof(AuthorizeAttribute))!;
        Assert.AreEqual("admin", authorization.Roles);
    }

    [TestMethod]
    public async Task OnlySasIsAllowedEvenWithObsoleteOwnerSettings()
    {
        await using var f = await Fixture.Create(); PrepareSas(f);
        f.Configuration["FACTURACION_EMISOR_ACTIVO"] = "dueno";
        f.Configuration["Facturacion:Emisores:dueno:Cuit"] = "20358549684";
        Assert.AreEqual("sas", f.Config.EmisorActivo);
        Assert.ThrowsException<FiscalException>(() => f.Config.Emisor("dueno", "homologation"));
        Assert.IsTrue(new ConfiguracionFiscalService(f.Db, f.Config, new FakeArca()).Obtener().Perfiles.All(p => p.EmisorId == "sas"));
    }
}
