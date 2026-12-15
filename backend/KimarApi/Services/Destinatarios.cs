using System.Net.Mail;

namespace KimarApi.Services;

public static class Destinatarios
{
    public static string? Normalizar(string? valor, int? maximo = null)
    {
        if (string.IsNullOrWhiteSpace(valor) || valor.Any(char.IsControl)) return null;
        var correos = valor.Split(',', StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (correos.Length > maximo) return null;
        foreach (var correo in correos)
        {
            if (correo.Length is 0 or > 254 || correo.Contains(';') ||
                !MailAddress.TryCreate(correo, out var direccion) || direccion.Address != correo)
                return null;
        }
        return string.Join(", ", correos);
    }
}
