namespace KimarApi.Models.DTOs;

public record ReceptorFiscal(string RazonSocial, string Cuit, int CondicionIva, string Domicilio);
public record ItemFiscal(string Descripcion, decimal Cantidad, string Unidad, decimal Precio, decimal Neto, decimal Iva, Guid? ProductoId = null);
public record EmisorFiscal(string Id, string Cuit, string RazonSocial, string Domicilio, string IngresosBrutos,
    string InicioActividades, int PuntoVenta);
public record ActividadFiscal(long Id, string Descripcion, short Orden);
public record DatosEmision(int Concepto = 1, DateOnly? ServicioDesde = null, DateOnly? ServicioHasta = null,
    DateOnly? VencimientoPago = null, List<ActividadFiscal>? Actividades = null);
public record DatosFiscales(EmisorFiscal Emisor, ReceptorFiscal Receptor, List<ItemFiscal> Items, string? Observaciones,
    DatosEmision? Emision = null);
public record PreviewFacturaRequest(Guid ClienteId, IList<ItemVentaRequest> Items, ReceptorFiscal Receptor,
    IList<string> Descripciones, string? Observaciones = null);
public record NotaCreditoRequest(string Motivo, string EfectoComercial, DateOnly? VencimientoPago = null); // anular_venta | correccion_fiscal
public record CorregirFiscalRequest(ReceptorFiscal Receptor, IList<string> Descripciones, string? Observaciones, DateOnly Fecha, string? HuellaVenta = null, bool ConfirmarSinCambios = false);
public record ComprobanteFiscalDto(Guid Id, Guid? VentaId, string EmisorId, string Ambiente, int Tipo,
    int PuntoVenta, long? Numero, string? NumeroCompleto, DateOnly Fecha, decimal Neto, decimal Iva, decimal Total,
    string Estado, string? Cae, DateOnly? VencimientoCae, DatosFiscales Datos, Guid? ComprobanteOrigenId,
    Guid? ReemplazaId, string? Motivo, string? EfectoComercial, string? UltimoError, string? ObservacionesArca,
    int Intentos, DateTime? ProximoIntento, DateTime? UltimoIntento, DateTime FechaCreacion, bool PdfDisponible, string? ErrorPdf,
    string Origen = "venta", Guid? ClienteId = null);

public record ItemLibreRequest(Guid? ProductoId, string Descripcion, string Unidad, decimal Cantidad, decimal PrecioUnitario);
public record PreviewLibreRequest(Guid? ClienteId, ReceptorFiscal Receptor, DateOnly Fecha,
    IList<ItemLibreRequest> Items, string? Observaciones = null, Guid? ComprobanteId = null, string? Accion = null,
    DatosEmision? Emision = null);
public record ConfirmarLibreRequest(Guid RevisionId, Guid OperacionId);
