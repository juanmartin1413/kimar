using System.Text;
using System.Xml.Linq;
using KimarApi.Models.DTOs;
using KimarApi.Services.Facturacion;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class DatosEmisionTests
{
    private static DatosEmision Services(int concepto = 2) => new(concepto, FiscalRules.Hoy.AddDays(-20), FiscalRules.Hoy, FiscalRules.Hoy,
        [new(492290, "Servicio de transporte", 1)]);

    [TestMethod]
    public void HistoricalDocumentsRemainProductsWithoutServiceFields()
    {
        var c = Fixture.Document(Guid.NewGuid(), Guid.NewGuid());
        var xml = ArcaClient.BuildDetail(c, null);
        Assert.AreEqual("1", xml.Elements().Single(x => x.Name.LocalName == "Concepto").Value);
        Assert.IsFalse(xml.Elements().Any(x => x.Name.LocalName is "Actividades" or "FchServDesde" or "FchServHasta" or "FchVtoPago"));
        FiscalRules.ValidateEmision(null, c.Fecha);
    }

    [DataTestMethod]
    [DataRow(2)]
    [DataRow(3)]
    public void ServicesAndMixedPreserveDatesActivitiesAndPdf(int concepto)
    {
        var c = Fixture.Document(Guid.NewGuid(), Guid.NewGuid());
        var data = FiscalRules.Deserialize<DatosFiscales>(c.DatosJson) with { Emision = Services(concepto), Observaciones = "Entrega coordinada" };
        c.DatosJson = FiscalRules.Serialize(data);
        FiscalRules.ValidateEmision(data.Emision, c.Fecha);
        var xml = ArcaClient.BuildDetail(c, null);
        Assert.AreEqual(concepto.ToString(), xml.Elements().Single(x => x.Name.LocalName == "Concepto").Value);
        Assert.AreEqual(FiscalRules.Hoy.AddDays(-20).ToString("yyyyMMdd"), xml.Elements().Single(x => x.Name.LocalName == "FchServDesde").Value);
        Assert.AreEqual("492290", xml.Descendants().Single(x => x.Name.LocalName == "Actividad").Value);
        c.Estado = "autorizado"; c.Numero = 1; c.Cae = "12345678901234"; c.VencimientoCae = FiscalRules.Hoy.AddDays(10);
        var text = Encoding.Latin1.GetString(FiscalPdf.Render(c, null));
        StringAssert.Contains(text, "Servicio de transporte");
        StringAssert.Contains(text, "Entrega coordinada");
        StringAssert.Contains(text, "Vencimiento de pago");
    }

    [TestMethod]
    public void IncompleteOrInvertedServiceDatesAndDuplicateActivitiesAreRejected()
    {
        foreach (var bad in new[] { Services() with { Concepto = 0 }, Services() with { Concepto = 1 },
            Services() with { ServicioDesde = null }, Services() with { ServicioHasta = null },
            Services() with { VencimientoPago = null }, Services() with { ServicioDesde = FiscalRules.Hoy.AddDays(1) },
            Services() with { VencimientoPago = FiscalRules.Hoy.AddDays(-1) },
            Services() with { Actividades = [new(1, "A", 1), new(1, "A", 1)] } })
            Assert.ThrowsException<FiscalException>(() => FiscalRules.ValidateEmision(bad, FiscalRules.Hoy));
        // El vencimiento de una NC también se confirma para su nueva fecha.
        Assert.ThrowsException<FiscalException>(() => FiscalRules.ValidateEmision(Services(), FiscalRules.Hoy.AddDays(1), 3));
    }

    [TestMethod]
    public void ServiceWindowAllowsTenDaysButDoesNotRenewExpiredDates()
    {
        FiscalRules.ValidateDate(FiscalRules.Hoy.AddDays(-10), 2);
        FiscalRules.ValidateDate(FiscalRules.Hoy.AddDays(10), 3);
        Assert.ThrowsException<FiscalException>(() => FiscalRules.ValidateDate(FiscalRules.Hoy.AddDays(-11), 2));
        Assert.ThrowsException<FiscalException>(() => FiscalRules.ValidateDate(FiscalRules.Hoy.AddDays(6), 1));
    }

    [TestMethod]
    public void ActivityCatalogOrdersPrimaryAndDistinguishesEmptyFromFailure()
    {
        XDocument Response(string content) => XDocument.Parse($"<Envelope><FEParamGetActividadesResult>{content}</FEParamGetActividadesResult></Envelope>");
        var list = ArcaClient.ParseActividades(Response("<ResultGet><ActividadesTipo><Id>2</Id><Orden>2</Orden><Desc>Secundaria</Desc></ActividadesTipo><ActividadesTipo><Id>1</Id><Orden>1</Orden><Desc>Principal</Desc></ActividadesTipo></ResultGet>"));
        Assert.AreEqual(1L, list[0].Id);
        Assert.AreEqual(0, ArcaClient.ParseActividades(Response("<ResultGet/> ")).Count);
        Assert.ThrowsException<FiscalException>(() => ArcaClient.ParseActividades(Response("<Errors><Err><Code>1</Code><Msg>No disponible</Msg></Err></Errors>")));
        Assert.ThrowsException<ArcaTransientException>(() => ArcaClient.ParseActividades(XDocument.Parse("<Envelope/>")));
        Assert.ThrowsException<ArcaTransientException>(() => ArcaClient.ParseActividades(Response("<ResultGet><ActividadesTipo><Id>1</Id></ActividadesTipo></ResultGet>")));
    }

    [TestMethod]
    public void ActivityNoResults602IsEmptyButOtherErrorsRemainVisible()
    {
        const string emptyError = "<Err><Code>602</Code><Msg>Sin Resultados: - Metodo FEParamGetActividades</Msg></Err>";
        XDocument Response(string errors, string result = "") => XDocument.Parse($"<soap:Envelope xmlns:soap='http://schemas.xmlsoap.org/soap/envelope/'><soap:Body><FEParamGetActividadesResponse xmlns='http://ar.gov.afip.dif.FEV1/'><FEParamGetActividadesResult>{result}<Errors>{errors}</Errors></FEParamGetActividadesResult></FEParamGetActividadesResponse></soap:Body></soap:Envelope>");
        Assert.AreEqual(0, ArcaClient.ParseActividades(Response(emptyError)).Count);
        Assert.ThrowsException<FiscalException>(() => ArcaClient.ParseActividades(Response(emptyError + "<Err><Code>500</Code><Msg>Error interno</Msg></Err>")));
        Assert.ThrowsException<FiscalException>(() => ArcaClient.ParseActividades(Response("<Err><Code>600</Code><Msg>Credenciales inválidas</Msg></Err>")));
        Assert.ThrowsException<FiscalException>(() => ArcaClient.ParseActividades(Response(emptyError,
            "<ResultGet><ActividadesTipo><Id>463130</Id><Orden>1</Orden><Desc>Venta de pescado</Desc></ActividadesTipo></ResultGet>")));
    }

    [TestMethod]
    public async Task ServiceInvoiceCreditAndReplacementPreserveSnapshot()
    {
        await using var f = await Fixture.Create();
        var req = new PreviewLibreRequest(null, new("Cliente", "20123456786", 1, "Calle 1"), FiscalRules.Hoy,
            [new(null, "Servicio", "unidad", 1, 100)], Emision: Services());
        var revision = await f.Service.PreviewLibreAsync(req, f.User, default);
        var invoice = await f.Service.ConfirmarLibreAsync(new(revision.Id, Guid.NewGuid()), f.User, default);
        var fake = new FakeArca { LoseResponse = true };
        await f.Processor(fake).ProcessAsync(invoice.Id, default);
        invoice.ProximoIntento = DateTime.UtcNow.AddSeconds(-1); await f.Db.SaveChangesAsync();
        await f.Processor(fake).ProcessAsync(invoice.Id, default);
        Assert.AreEqual(1, fake.Emissions);
        Assert.AreEqual("autorizado", invoice.Estado);
        var nc = await f.Service.CrearNcAsync(invoice.Id, new("Corrección", "correccion_fiscal", FiscalRules.Hoy), f.User, default);
        Assert.AreEqual(2, FacturacionService.Map(nc).Datos.Emision!.Concepto);
        Assert.AreEqual(Services().ServicioDesde, FacturacionService.Map(nc).Datos.Emision!.ServicioDesde);
        await f.Processor(new FakeArca()).ProcessAsync(nc.Id, default);
        var replacement = await f.Service.PreviewLibreAsync(req with { ComprobanteId = invoice.Id, Accion = "reemplazar" }, f.User, default);
        Assert.AreEqual(492290L, FacturacionService.Map(replacement).Datos.Emision!.Actividades![0].Id);
    }
}
