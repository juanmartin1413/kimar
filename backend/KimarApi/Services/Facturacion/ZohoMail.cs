using System.Net.Http.Headers;
using System.Text.Json;

namespace KimarApi.Services.Facturacion;

public record AdjuntoCorreo(string Nombre, byte[] Contenido, string Tipo = "application/pdf");
public record CorreoFiscal(string Email, string Asunto, string Html, IReadOnlyList<AdjuntoCorreo> Adjuntos);

public interface ICorreoFiscal
{
    Task<bool> EnviarAsync(CorreoFiscal correo, Func<Task> antesDeEnviar, CancellationToken ct);
}

public class ZohoMail(IHttpClientFactory clients, IConfiguration config) : ICorreoFiscal
{
    readonly SemaphoreSlim tokenGate = new(1);
    string? token;
    string? accountId;
    DateTime renovar;
    string Remitente => config["ZohoMail:Remitente"] ?? "comprobantes@kimarcompany.com.ar";
    string MailUrl => (config["ZohoMail:MailUrl"] ?? "https://mail.zoho.com").TrimEnd('/');

    async Task<string> CuentaAsync(HttpClient http, CancellationToken ct)
    {
        await tokenGate.WaitAsync(ct);
        try
        {
            if (token == null || renovar <= DateTime.UtcNow)
            {
                var url = (config["ZohoMail:AccountsUrl"] ?? "https://accounts.zoho.com").TrimEnd('/');
                using var form = new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["grant_type"] = "refresh_token", ["refresh_token"] = config["ZohoMail:RefreshToken"]!,
                    ["client_id"] = config["ZohoMail:ClientId"]!, ["client_secret"] = config["ZohoMail:ClientSecret"]!
                });
                using var response = await http.PostAsync(url + "/oauth/v2/token", form, ct);
                response.EnsureSuccessStatusCode();
                var data = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                token = data.GetProperty("access_token").GetString() ?? throw new InvalidDataException();
                renovar = DateTime.UtcNow.AddSeconds(data.GetProperty("expires_in").GetInt32() - 60);
            }
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Zoho-oauthtoken", token);
            if (accountId == null)
            {
                var accounts = await http.GetFromJsonAsync<JsonElement>(MailUrl + "/api/accounts", ct);
                accountId = accounts.GetProperty("data").EnumerateArray()
                    .First(a => string.Equals(a.GetProperty("primaryEmailAddress").GetString(), Remitente, StringComparison.OrdinalIgnoreCase))
                    .GetProperty("accountId").ToString();
            }
            return accountId;
        }
        finally { tokenGate.Release(); }
    }

    public async Task<bool> EnviarAsync(CorreoFiscal correo, Func<Task> antesDeEnviar, CancellationToken ct)
    {
        using var http = clients.CreateClient(nameof(ZohoMail));
        var cuenta = await CuentaAsync(http, ct);
        var url = $"{MailUrl}/api/accounts/{cuenta}/messages";
        using var form = new MultipartFormDataContent();
        foreach (var adjunto in correo.Adjuntos)
        {
            var bytes = new ByteArrayContent(adjunto.Contenido);
            bytes.Headers.ContentType = new MediaTypeHeaderValue(adjunto.Tipo);
            form.Add(bytes, "attach", adjunto.Nombre);
        }
        using var upload = await http.PostAsync(url + "/attachments?uploadType=multipart&isInline=false", form, ct);
        upload.EnsureSuccessStatusCode();
        var files = (await upload.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("data");
        var attachments = files.EnumerateArray().Select(file => new {
            storeName = file.GetProperty("storeName").GetString(), attachmentPath = file.GetProperty("attachmentPath").GetString(),
            attachmentName = file.GetProperty("attachmentName").GetString()
        }).ToArray();
        if (attachments.Length != correo.Adjuntos.Count || attachments.Any(a => string.IsNullOrWhiteSpace(a.attachmentPath) ||
            string.IsNullOrWhiteSpace(a.storeName) || string.IsNullOrWhiteSpace(a.attachmentName)) ||
            attachments.Select(a => a.attachmentPath).Distinct().Count() != attachments.Length)
            throw new InvalidDataException("Zoho no confirmó todos los adjuntos del correo.");
        var message = new { fromAddress = $"Comprobantes KIMAR <{Remitente}>", toAddress = correo.Email, subject = correo.Asunto,
            content = correo.Html, mailFormat = "html", attachments };
        await antesDeEnviar();
        using var sent = await http.PostAsJsonAsync(url, message, ct);
        // Un rechazo explícito permite reintentar. Un fallo del servidor podría ser posterior al envío.
        if ((int)sent.StatusCode is >= 400 and < 500 and not 408) return false;
        sent.EnsureSuccessStatusCode();
        var result = await sent.Content.ReadFromJsonAsync<JsonElement>(ct);
        int code = result.GetProperty("status").GetProperty("code").GetInt32();
        if (code is >= 400 and < 500 and not 408) return false;
        if (code is not (>= 200 and < 300)) throw new InvalidDataException("Respuesta de envío sin confirmar.");
        return true;
    }
}
