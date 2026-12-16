using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;

namespace KimarApi.Services;

public static class DireccionesEntrega
{
    public static string[] Normalizar(string[]? alternativas) =>
        (alternativas ?? []).Where(d => !string.IsNullOrWhiteSpace(d)).Select(d => d.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static string? Resolver(Cliente cliente, string? seleccion, string? guardada = null)
    {
        if (guardada is not null && (seleccion is null || seleccion == guardada)) return guardada;
        var calle = string.Join(" ", new[] { cliente.Calle, cliente.Altura }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
        var principal = calle.Length == 0 ? null : string.Join(", ", new[] { calle, cliente.Localidad, cliente.Provincia, cliente.CodigoPostal }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
        var opciones = Normalizar([principal ?? "", .. cliente.DireccionesAlternativas ?? []]);
        if (!string.IsNullOrWhiteSpace(seleccion) && opciones.Contains(seleccion)) return seleccion;
        if (!string.IsNullOrWhiteSpace(seleccion) || opciones.Length > 1)
            throw new FiscalException("Elegí una dirección de entrega vigente del cliente.");
        return opciones.FirstOrDefault();
    }
}
