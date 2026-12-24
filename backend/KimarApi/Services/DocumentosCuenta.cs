using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;

namespace KimarApi.Services;

internal static class DocumentosCuenta
{
    public static ComprobanteFiscal? FacturaVenta(Venta venta) =>
        venta.Comprobantes.FirstOrDefault(c => c.Tipo == 1 && c.Estado == "autorizado"
            && $"{c.PuntoVenta:D5}-{c.Numero:D8}" == venta.NroFactura);

    public static bool Disponible(ComprobanteFiscal? factura, FiscalConfig? config) =>
        config != null && factura is { Tipo: 1, Estado: "autorizado", RutaPdf: not null }
        && File.Exists(Path.Combine(config.StorageRoot, factura.RutaPdf));
}
