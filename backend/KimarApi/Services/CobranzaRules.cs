using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;

namespace KimarApi.Services;

public record AplicacionPagoRequest(Guid CobranzaId, decimal Monto);
public record PreviewPagoRequest(Guid ClienteId, decimal Monto, Guid? PrioridadId = null, Guid? GrupoId = null);
public record ConfirmarPagoRequest(Guid OperacionId, Guid ClienteId, DateOnly Fecha, decimal Monto,
    string FormaPago, string? Observaciones, string Version, List<AplicacionPagoRequest> Imputaciones, Guid? GrupoId = null, Guid[]? Coincidencias = null);
public record DeudaPagoDto(Guid CobranzaId, Guid? VentaId, string? NroRemito, DateOnly Vencimiento,
    decimal Saldo, decimal Aplicar, string? NroFactura = null, string? ClienteNombre = null, string Origen = "venta", DateOnly FechaOperacion = default, bool SinEntregar = false);

public static class CobranzaRules
{
    public static decimal Saldo(Cobranza c) => c.Estado == "cancelado" ? 0 : c.Monto - c.PagadoHistorico - c.Imputaciones.Where(i => i.RevertidaEn == null).Sum(i => i.Monto);

    public static string Origen(Cobranza c) => c.FacturaLibreId != null ? "libre" : c.VentaId != null ? "venta" : "manual";
    public static string? Factura(Cobranza c) => c.FacturaLibre is { } f ? $"{f.PuntoVenta:D5}-{f.Numero:D8}" : c.Venta?.NroFactura ?? c.FacturaExterna;
    public static DeudaPagoDto Fila(Cobranza c, decimal saldo, decimal aplicar) =>
        new(c.Id, c.VentaId, c.Venta?.NroRemito ?? c.RemitoExterno, c.Fecha, saldo, aplicar, Factura(c), c.Cliente?.Nombre, Origen(c), Operacion(c), c.Venta is { EstadoEntrega: not "entregado" });

    public static DateOnly Operacion(Cobranza c) =>
        c.FacturaLibre?.Fecha ?? c.FechaOperacion ?? c.Venta?.FechaEntrega ?? c.Fecha;

    public static IOrderedEnumerable<Cobranza> OrdenarPendientes(IEnumerable<Cobranza> compromisos, Guid? prioridad = null) =>
        compromisos.Where(c => Saldo(c) > 0).OrderBy(c => c.Id == prioridad ? 0 : 1)
            .ThenBy(Operacion).ThenBy(c => c.FechaCreacion).ThenBy(c => c.Id);

    public static List<DeudaPagoDto> Proponer(IEnumerable<Cobranza> compromisos, decimal monto, Guid? prioridad, bool permiteExcedente = false)
    {
        if (monto <= 0 || monto != FiscalRules.Money(monto)) throw new FiscalException("Ingresá un importe positivo con hasta dos decimales.");
        var deudas = OrdenarPendientes(compromisos, prioridad).ToList();
        if (prioridad.HasValue && !deudas.Any(c => c.Id == prioridad)) throw new FiscalException("La cobranza seleccionada ya no tiene saldo disponible.");
        if (!permiteExcedente && monto > deudas.Sum(Saldo)) throw new FiscalException("El monto supera la deuda disponible del cliente.");
        return deudas.Select(c => {
            var saldo = Saldo(c);
            var aplicar = Math.Min(monto, saldo);
            monto -= aplicar;
            return Fila(c, saldo, aplicar);
        }).ToList();
    }

    public static void ValidarAplicaciones(List<Cobranza> deudas, decimal monto, List<AplicacionPagoRequest> aplicaciones)
    {
        if (aplicaciones.Count == 0 || aplicaciones.Select(i => i.CobranzaId).Distinct().Count() != aplicaciones.Count ||
            aplicaciones.Sum(i => i.Monto) != monto || aplicaciones.Any(i => i.Monto <= 0 || i.Monto != FiscalRules.Money(i.Monto) ||
            !deudas.Any(c => c.Id == i.CobranzaId && i.Monto <= Saldo(c))))
            throw new FiscalException("La distribución debe coincidir con el pago y respetar los saldos del cliente.");
    }

    // Proyección de movimientos para cuenta corriente y reportes: pendiente = saldo, cobrado = imputación.
    public static IEnumerable<CobranzaDto> Movimientos(Cobranza c)
    {
        if (Saldo(c) > 0)
            yield return new(c.Id, c.VentaId, c.ClienteId, c.Cliente?.Nombre ?? "", c.Fecha, Saldo(c), "", "pendiente", c.Observaciones, c.FechaCreacion, null, null,
                Origen(c), c.FechaOperacion ?? c.Venta?.FechaEntrega, c.Venta?.NroRemito ?? c.RemitoExterno, Factura(c), c.Monto);
        foreach (var i in c.Imputaciones.Where(i => i.RevertidaEn == null))
            yield return new(i.Id, c.VentaId, c.ClienteId, c.Cliente?.Nombre ?? "", i.Pago.Fecha, i.Monto,
                i.Pago.FormaPago, "cobrado", i.Pago.Observaciones, i.Pago.FechaCreacion, i.Pago.Fecha, i.PagoId, Origen(c));
    }

    public static bool HorarioValido(DateOnly fecha, TimeOnly? desde, TimeOnly? hasta) =>
        fecha != default && (!hasta.HasValue || (desde.HasValue && hasta > desde));
}
