using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KimarApi.Services.Facturacion;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class ZohoMailTests
{
    sealed class ZohoSimulado : HttpMessageHandler, IHttpClientFactory
    {
        public bool Preparado;
        public int Mensajes;
        public HttpClient CreateClient(string name) => new(this, false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            object result;
            switch (req.RequestUri!.AbsolutePath)
            {
                case "/oauth/v2/token":
                    result = new { access_token = "simulado", expires_in = 3600 };
                    break;
                case "/api/accounts":
                    result = new { data = new[] { new { primaryEmailAddress = "comprobantes@kimarcompany.com.ar", accountId = "42" } } };
                    break;
                case "/api/accounts/42/messages/attachments":
                    Assert.AreEqual("?uploadType=multipart&isInline=false", req.RequestUri.Query);
                    Assert.AreEqual("multipart/form-data", req.Content!.Headers.ContentType!.MediaType);
                    var parts = ((MultipartFormDataContent)req.Content).ToArray();
                    Assert.AreEqual(3, parts.Length);
                    Assert.AreEqual("image/png", parts[2].Headers.ContentType!.MediaType);
                    var part = parts[0];
                    Assert.AreEqual("attach", part.Headers.ContentDisposition!.Name!.Trim('"'));
                    Assert.AreEqual("FC.pdf", part.Headers.ContentDisposition.FileName!.Trim('"'));
                    Assert.AreEqual("application/pdf", part.Headers.ContentType!.MediaType);
                    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, await part.ReadAsByteArrayAsync(ct));
                    Assert.AreEqual("Remito-42.pdf", parts[1].Headers.ContentDisposition!.FileName!.Trim('"'));
                    CollectionAssert.AreEqual(new byte[] { 4, 5 }, await parts[1].ReadAsByteArrayAsync(ct));
                    result = new { data = new[] { new { attachmentName = "FC.pdf", attachmentPath = "/Mail/FC.pdf", storeName = "123" },
                        new { attachmentName = "Remito-42.pdf", attachmentPath = "/Mail/remito", storeName = "456" },
                        new { attachmentName = "Datos.png", attachmentPath = "/Mail/datos", storeName = "789" } } };
                    break;
                case "/api/accounts/42/messages":
                    Assert.IsTrue(Preparado);
                    Assert.AreEqual("Zoho-oauthtoken simulado", req.Headers.Authorization!.ToString());
                    var data = await req.Content!.ReadFromJsonAsync<JsonElement>(ct);
                    Assert.AreEqual("html", data.GetProperty("mailFormat").GetString());
                    Assert.AreEqual("uno@example.invalid, dos@example.invalid", data.GetProperty("toAddress").GetString());
                    Assert.AreEqual("/Mail/datos", data.GetProperty("attachments")[2].GetProperty("attachmentPath").GetString());
                    Assert.AreEqual("Comprobantes KIMAR <comprobantes@kimarcompany.com.ar>", data.GetProperty("fromAddress").GetString());
                    Assert.AreEqual("/Mail/FC.pdf", data.GetProperty("attachments")[0].GetProperty("attachmentPath").GetString());
                    Assert.AreEqual("/Mail/remito", data.GetProperty("attachments")[1].GetProperty("attachmentPath").GetString());
                    Mensajes++;
                    result = new { status = new { code = 200 } };
                    break;
                default: throw new InvalidOperationException();
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) };
        }
    }

    [TestMethod]
    public async Task EnviaElAdjuntoDesdeLaCasillaAutorizada()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["ZohoMail:ClientId"] = "test", ["ZohoMail:ClientSecret"] = "test", ["ZohoMail:RefreshToken"] = "test"
        }).Build();
        using var http = new ZohoSimulado();
        var zoho = new ZohoMail(http, config);
        var ok = await zoho.EnviarAsync(new("uno@example.invalid, dos@example.invalid", "Factura", "Hola",
            [new("FC.pdf", [1, 2, 3]), new("Remito-42.pdf", [4, 5]), new("Datos.png", [6, 7], "image/png")]),
            () => { http.Preparado = true; return Task.CompletedTask; }, default);
        Assert.IsTrue(ok);
        Assert.AreEqual(1, http.Mensajes);
    }
}
