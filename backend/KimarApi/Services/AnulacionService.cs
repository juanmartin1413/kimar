using KimarApi.Data;
using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services;

public record DestinoStock(Guid ProductoId, Guid? CalidadId, decimal Reingresa, decimal Perdida);
public record RegistroDestino(Guid OperacionId, Guid UsuarioId, DateTime Fecha, string Nota, List<DestinoStock> Destinos);
public record SolicitudAnulacion(Guid OperacionId, string Version, string Motivo, string Observaciones,
    DateOnly FechaHecho, string? NcExterna, List<DestinoStock> Destinos);
public record ResolverDestino(Guid OperacionId, string Nota, List<DestinoStock> Destinos);
public record LineaAnulacion(Guid ProductoId, Guid? CalidadId, string Nombre, string Unidad, decimal Cantidad,
    decimal Reingresado, decimal Perdido, decimal Pendiente);
public record RevisionAnulacion(string Version, decimal Liberado, decimal DeudaCancelada, decimal ComisionLiquidada,
    string AccionFiscal, decimal TotalNc, List<LineaAnulacion> Lineas, DateOnly Hoy, string[] Motivos);

public class AnulacionService(KimarDbContext db, StockService stock)
{
    public static readonly string[] Motivos = ["Error de carga", "Venta duplicada", "Cliente incorrecto",
        "Cancelación del cliente", "Pedido rechazado", "Entrega no realizada", "Devolución total",
        "Error de productos, cantidades o precios", "Otro motivo"];

    public IQueryable<Venta> Consulta => db.Ventas.AsSplitQuery().Include(v => v.Anulacion)
        .Include(v => v.Items).ThenInclude(i => i.Calidad).Include(v => v.MovimientosStock)
        .Include(v => v.Cobranzas).ThenInclude(c => c.Imputaciones).Include(v => v.Comprobantes);

    public static List<RegistroDestino> Historial(Venta v) =>
        FiscalRules.Deserialize<List<RegistroDestino>>(v.Anulacion?.HistorialJson ?? "[]");

    public static List<LineaAnulacion> Lineas(Venta v)
    {
        var eventos = Historial(v).SelectMany(x => x.Destinos).ToList();
        return v.Items.GroupBy(i => (i.ProductoId, i.CalidadId)).OrderBy(g => g.Key.ProductoId).ThenBy(g => g.Key.CalidadId).Select(g => {
            var item = g.First();
            var movimientos = v.MovimientosStock.Where(m => (m.ProductoId, m.CalidadId) == g.Key).ToList();
            var neto = movimientos.Sum(m => m.Tipo == "salida" ? m.Cantidad : -m.Cantidad);
            var perdidas = eventos.Where(d => (d.ProductoId, d.CalidadId) == g.Key).Sum(d => d.Perdida);
            var cantidad = g.Sum(i => i.Cantidad);
            var devuelto = movimientos.Where(m => m.Motivo == "anulacion_venta").Sum(m => m.Cantidad);
            return new LineaAnulacion(item.ProductoId, item.CalidadId,
                item.Descripcion + (item.Calidad == null ? "" : " · " + item.Calidad.Nombre), item.Unidad,
                cantidad, devuelto, perdidas, Math.Max(0, Math.Min(cantidad - devuelto, neto) - perdidas));
        }).ToList();
    }

    static IEnumerable<ComprobanteFiscal> Vigentes(Venta v) => v.Comprobantes.Where(c => c.Tipo == 1 && c.Estado == "autorizado"
        && !v.Comprobantes.Any(n => n.ComprobanteOrigenId == c.Id && n.Estado == "autorizado"));

    static bool Incierta(ComprobanteFiscal c) => c.Tipo == 1 && c.Numero != null && c.Estado != "autorizado";

    public static string EstadoFiscal(Venta v)
    {
        if (v.Comprobantes.Any(Incierta)) return "Conciliar factura";
        var nc = v.Comprobantes.Where(c => c.Tipo == 3 && c.EfectoComercial == "anular_venta").ToList();
        if (nc.Any(c => c.Estado is "rechazado" or "requiere_atencion")) return "NC requiere atención";
        if (nc.Any(c => c.Estado != "autorizado")) return "NC pendiente";
        if (Vigentes(v).Any()) return "Revisar NC";
        if (nc.Count > 0) return "NC autorizada";
        if (!v.EmitirFactura && !string.IsNullOrWhiteSpace(v.NroFactura)) return "NC externa";
        return "Sin NC pendiente";
    }

    public async Task<RevisionAnulacion> Revisar(Venta v)
    {
        if (v.AnuladaEn != null) throw new FiscalException("La venta ya está anulada.");
        var pagos = v.Cobranzas.SelectMany(c => c.Imputaciones).Where(i => i.RevertidaEn == null).OrderBy(i => i.Id)
            .Select(i => new { i.Id, i.PagoId, i.Monto }).ToList();
        var cobrado = pagos.Sum(p => p.Monto);
        var liquidada = await db.ComisionDetalles.Where(d => d.VentaId == v.Id).SumAsync(d => d.Importe);
        var lineas = Lineas(v);
        var docs = v.Comprobantes.OrderBy(c => c.Id).Select(c => new { c.Id, c.Estado, c.Numero, c.Total, c.EfectoComercial });
        var huella = ComisionService.Hash(new { v.Id, v.ClienteId, v.VendedorId, v.Total, v.FechaEntrega, v.EstadoEntrega,
            v.RepartidorId, v.MedioEnvio, v.FechaEntregado, v.NroFactura, v.NroRemito, v.Observaciones, pagos, liquidada, lineas, docs,
            items = v.Items.OrderBy(i => i.Id).Select(i => new { i.Id, i.Cantidad, i.PrecioUnitario }) });
        if (v.Comprobantes.Any(c => c.Tipo == 3 && c.Estado != "autorizado" && c.EfectoComercial != "anular_venta"))
            throw new FiscalException("Resolvé la NC de corrección fiscal pendiente antes de anular.");
        var facturas = Vigentes(v).ToList();
        var accion = v.Comprobantes.Any(Incierta) ? "Conciliar con ARCA y emitir NC si la factura fue autorizada"
            : facturas.Count > 0 ? "Emitir o completar NC total"
            : !v.EmitirFactura && !string.IsNullOrWhiteSpace(v.NroFactura) ? "Documentar NC externa"
            : v.Comprobantes.Any(c => c.Tipo == 1 && c.Estado != "autorizado") ? "Cerrar solicitud sin emitir" : "Sin emisión pendiente";
        return new(huella, cobrado, Math.Max(0, v.Total - cobrado), liquidada, accion, facturas.Sum(f => f.Total), lineas, FiscalRules.Hoy, Motivos);
    }

    async Task<Venta> Bloquear(Guid id)
    {
        await db.Database.ExecuteSqlRawAsync("""LOCK TABLE "Ventas", "ItemsVenta", "Cobranzas", "Vendedores", "PagosCliente", "StockPorProducto" IN SHARE ROW EXCLUSIVE MODE""");
        return await Consulta.SingleOrDefaultAsync(v => v.Id == id) ?? throw new FiscalException("Venta inexistente.");
    }

    public async Task Confirmar(Guid id, SolicitudAnulacion req, Guid usuario)
    {
        await using var gate = new FiscalLock(db, FiscalRules.LockKey("editar-venta:" + id));
        if (!await gate.TryAcquireAsync(default)) throw new FiscalException("Operación fiscal en curso. Actualizá la venta.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var v = await Bloquear(id);
        var huella = ComisionService.Hash(new { req, usuario });
        if (v.Anulacion?.Huella == huella) return;
        if (req.OperacionId == Guid.Empty || await db.AnulacionesVenta.AnyAsync(a => a.OperacionId == req.OperacionId))
            throw new FiscalException("Identificador de operación inválido o reutilizado.");
        var rev = await Revisar(v);
        if (rev.Version != req.Version) throw new FiscalException("La venta cambió. Volvé a revisar la anulación.");
        if (!Motivos.Contains(req.Motivo) || string.IsNullOrWhiteSpace(req.Observaciones) || req.Observaciones.Length > 500 ||
            req.FechaHecho > FiscalRules.Hoy || req.FechaHecho == default)
            throw new FiscalException("Revisá el motivo, las observaciones y la fecha del hecho.");
        if (rev.AccionFiscal == "Documentar NC externa" && (string.IsNullOrWhiteSpace(req.NcExterna) || req.NcExterna.Length > 150))
            throw new FiscalException("Documentá la referencia de la NC emitida externamente.");
        // Evitar que un correo automático de factura salga después de invalidar la operación.
        foreach (var factura in v.Comprobantes.Where(c => c.Tipo == 1 && c.Estado == "autorizado"))
        {
            var key = FiscalRules.LockKey("email:" + factura.Id);
            if (!await db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({key}) AS \"Value\"").SingleAsync())
                throw new FiscalException("Se está procesando un envío de la factura. Volvé a intentarlo.");
            await db.EnviosComprobantes.Where(e => e.ComprobanteFiscalId == factura.Id && e.Estado == "pendiente" && e.IntentoAutomatico != null)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.Estado, "cancelado").SetProperty(e => e.Procesado, DateTime.UtcNow));
        }
        var responsable = await db.Usuarios.Where(u => u.Id == usuario).Select(u => u.Nombre).SingleAsync();
        var a = new AnulacionVenta { VentaId = id, OperacionId = req.OperacionId, Huella = huella, UsuarioId = usuario,
            Responsable = responsable, FechaHecho = req.FechaHecho, Motivo = req.Motivo, Observaciones = req.Observaciones.Trim(),
            NcExterna = rev.AccionFiscal == "Documentar NC externa" ? req.NcExterna!.Trim() : null,
            Liberado = rev.Liberado, DeudaCancelada = rev.DeudaCancelada };
        db.AnulacionesVenta.Add(a);
        v.Anulacion = a;
        Invalidar(v, DateTime.UtcNow);
        foreach (var c in v.Comprobantes.Where(c => c.Tipo == 1 && c.Estado != "autorizado"))
        {
            if (c.Numero == null) { c.Estado = "cancelado"; c.ProximoIntento = null; }
            else { c.Estado = "desconocido"; c.ProximoIntento = DateTime.UtcNow; }
        }
        foreach (var f in Vigentes(v).ToList())
            if (!v.Comprobantes.Any(n => n.ComprobanteOrigenId == f.Id))
                db.ComprobantesFiscales.Add(FacturacionService.NuevaNc(f, new(a.Motivo, "anular_venta"), usuario));
        await Registrar(v, new(req.OperacionId, usuario, DateTime.UtcNow, a.Observaciones, req.Destinos), true);
        await tx.CommitAsync();
    }

    internal static void Invalidar(Venta v, DateTime fecha)
    {
        v.AnuladaEn = fecha;
        v.CreditoAplicado = v.Total;
        foreach (var c in v.Cobranzas)
        {
            c.Estado = "cancelado";
            foreach (var i in c.Imputaciones) i.RevertidaEn ??= fecha;
        }
    }

    public async Task Resolver(Guid id, ResolverDestino req, Guid usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var v = await Bloquear(id);
        if (v.Anulacion == null || req.OperacionId == Guid.Empty || string.IsNullOrWhiteSpace(req.Nota) || req.Nota.Length > 500)
            throw new FiscalException("Revisá la anulación y el detalle de la devolución.");
        var anterior = Historial(v).Find(r => r.OperacionId == req.OperacionId);
        if (anterior != null)
        {
            if (anterior.UsuarioId == usuario && anterior.Nota == req.Nota && anterior.Destinos.SequenceEqual(req.Destinos)) return;
            throw new FiscalException("Operación ya utilizada.");
        }
        await Registrar(v, new(req.OperacionId, usuario, DateTime.UtcNow, req.Nota, req.Destinos), false);
        await tx.CommitAsync();
    }

    async Task Registrar(Venta v, RegistroDestino registro, bool inicial)
    {
        var lineas = Lineas(v);
        var destinos = registro.Destinos;
        if (destinos.Count != lineas.Count || destinos.DistinctBy(d => (d.ProductoId, d.CalidadId)).Count() != destinos.Count ||
            (!inicial && destinos.All(d => d.Reingresa + d.Perdida == 0)))
            throw new FiscalException("Revisá los destinos de la mercadería.");
        foreach (var d in destinos)
        {
            var l = lineas.Find(l => l.ProductoId == d.ProductoId && l.CalidadId == d.CalidadId);
            if (l == null || d.Reingresa < 0 || d.Perdida < 0 || d.Reingresa + d.Perdida > l.Pendiente ||
                decimal.Round(d.Reingresa, 2) != d.Reingresa || decimal.Round(d.Perdida, 2) != d.Perdida)
                throw new FiscalException("Las cantidades exceden la mercadería pendiente o son inválidas.");
            if (d.Reingresa > 0)
                await stock.AplicarMovimientoAsync(new MovimientoStock { VentaId = v.Id, ProductoId = d.ProductoId,
                    CalidadId = d.CalidadId, Cantidad = d.Reingresa, UsuarioId = registro.UsuarioId, Fecha = FiscalRules.Hoy,
                    Tipo = "entrada", Motivo = "anulacion_venta", Observaciones = registro.Nota });
        }
        var historial = Historial(v);
        historial.Add(registro);
        v.Anulacion!.HistorialJson = FiscalRules.Serialize(historial);
        await db.SaveChangesAsync();
    }
}
