using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services.Facturacion;

public partial class FacturacionService
{
    public static List<ItemFiscal> CalculateLibreItems(IList<ItemLibreRequest> rows)
    {
        if (rows is null || rows.Count is < 1 or > 200 || rows.Any(i =>
            string.IsNullOrWhiteSpace(i.Descripcion) || i.Descripcion.Length > 300 ||
            string.IsNullOrWhiteSpace(i.Unidad) || i.Unidad.Length > 20 ||
            i.Cantidad <= 0 || i.Cantidad > 1000000 || i.PrecioUnitario <= 0 || i.PrecioUnitario > 100000000 ||
            i.Cantidad != FiscalRules.Money(i.Cantidad) || i.PrecioUnitario != FiscalRules.Money(i.PrecioUnitario)))
            throw new FiscalException("Ingresá de 1 a 200 ítems con descripción, unidad, cantidad y precio positivos (hasta dos decimales).");
        var items = rows.Select(i => {
            var neto = FiscalRules.Money(i.Cantidad * i.PrecioUnitario);
            return new ItemFiscal(i.Descripcion.Trim(), i.Cantidad, i.Unidad.Trim(), i.PrecioUnitario,
                neto, FiscalRules.Money(neto * .21m), i.ProductoId);
        }).ToList();
        // Distribute cents in row order, so row taxes equal the WSFE aggregate tax.
        var difference = FiscalRules.Money(items.Sum(i => i.Neto) * .21m) - items.Sum(i => i.Iva);
        if (items.Sum(i => i.Neto) + FiscalRules.Money(items.Sum(i => i.Neto) * .21m) > 9999999999999999.99m)
            throw new FiscalException("El total supera el máximo admitido.");
        for (var index = 0; difference != 0; index = (index + 1) % items.Count)
        {
            var cent = difference > 0 ? .01m : -.01m;
            if (items[index].Iva + cent < 0) continue;
            items[index] = items[index] with { Iva = items[index].Iva + cent };
            difference -= cent;
        }
        return items;
    }

    private void SetLibreData(ComprobanteFiscal c, DatosFiscales data)
    {
        c.DatosJson = FiscalRules.Serialize(data);
        c.ReceptorRazonSocial = data.Receptor.RazonSocial;
        c.ReceptorCuit = data.Receptor.Cuit;
        c.ReceptorCondicionIva = data.Receptor.CondicionIva;
        c.ReceptorDomicilio = data.Receptor.Domicilio;
        c.Neto = data.Items.Sum(i => i.Neto); c.Iva = data.Items.Sum(i => i.Iva); c.Total = c.Neto + c.Iva;
        db.RenglonesFiscalesLibres.RemoveRange(c.RenglonesLibres);
        c.RenglonesLibres = data.Items.Select((i, n) => new RenglonFiscalLibre {
            ComprobanteFiscalId = c.Id, Orden = n, ProductoId = i.ProductoId, Descripcion = i.Descripcion,
            Unidad = i.Unidad, Cantidad = i.Cantidad, Precio = i.Precio, Neto = i.Neto, Iva = i.Iva, Total = i.Neto + i.Iva
        }).ToList();
        db.RenglonesFiscalesLibres.AddRange(c.RenglonesLibres);
    }

    private async Task ValidateLibreAction(ComprobanteFiscal original, string? action, CancellationToken ct)
    {
        if (original.Origen != "libre" || original.ConfirmadoEn is null)
            throw new FiscalException("Elegí una factura libre confirmada.");
        if (action == "corregir")
        {
            if (original.Numero is not null || original.Estado is not ("rechazado" or "requiere_atencion"))
                throw new FiscalException("Solo se corrigen solicitudes rechazadas o que requieren atención, sin número reservado.");
        }
        else if (action == "reemplazar")
        {
            if (original.Tipo != 1 || original.Estado != "autorizado" ||
                !await db.ComprobantesFiscales.AnyAsync(n => n.ComprobanteOrigenId == original.Id && n.Estado == "autorizado" && n.EfectoComercial == "correccion_fiscal", ct) ||
                await db.ComprobantesFiscales.AnyAsync(n => n.ReemplazaId == original.Id, ct))
                throw new FiscalException("Se requiere una NC total autorizada por corrección fiscal sin reemplazo solicitado.");
        }
        else throw new FiscalException("Acción de revisión inválida.");
    }

    public async Task<ComprobanteFiscal> PreviewLibreAsync(PreviewLibreRequest req, Guid user, CancellationToken ct)
    {
        FiscalRules.ValidateReceptor(req.Receptor);
        FiscalRules.ValidateDate(req.Fecha, req.Emision?.Concepto ?? 1);
        if (req.Observaciones?.Length > 500) throw new FiscalException("Las observaciones admiten hasta 500 caracteres.");
        var items = CalculateLibreItems(req.Items);
        ComprobanteFiscal? original = null;
        if (req.ComprobanteId.HasValue)
        {
            original = await db.ComprobantesFiscales.AsNoTracking().SingleOrDefaultAsync(c => c.Id == req.ComprobanteId, ct)
                ?? throw new FiscalException("Comprobante inexistente.");
            await ValidateLibreAction(original, req.Accion, ct);
        }
        else if (req.Accion is not null) throw new FiscalException("Falta el comprobante de origen.");
        var originalData = original is null ? null : FiscalRules.Deserialize<DatosFiscales>(original.DatosJson);
        FiscalRules.ValidateEmision(req.Emision, req.Fecha, original?.Tipo ?? 1);
        static DatosEmision NcComparable(DatosEmision? e) => (e ?? new DatosEmision()) with {
            VencimientoPago = null, Actividades = e?.Actividades ?? [] };
        if (original?.Tipo == 3 && FiscalRules.Serialize(NcComparable(req.Emision)) !=
            FiscalRules.Serialize(NcComparable(originalData!.Emision)))
            throw new FiscalException("La NC conserva el concepto, período y actividades originales.");
        if (req.ClienteId.HasValue && req.ClienteId != original?.ClienteId &&
            !await db.Clientes.AnyAsync(c => c.Id == req.ClienteId && c.Activo, ct)) throw new FiscalException("Cliente inválido o inactivo.");
        var ids = items.Where(i => i.ProductoId.HasValue).Select(i => i.ProductoId!.Value).Distinct().ToList();
        var historicalIds = originalData?.Items.Where(i => i.ProductoId.HasValue).Select(i => i.ProductoId!.Value).ToList() ?? [];
        if (await db.Productos.CountAsync(p => ids.Contains(p.Id) && (p.Activo || historicalIds.Contains(p.Id)), ct) != ids.Count)
            throw new FiscalException("Hay productos inexistentes o inactivos.");
        var receptor = req.Receptor with { Cuit = FiscalRules.NormalizeCuit(req.Receptor.Cuit), RazonSocial = req.Receptor.RazonSocial.Trim(), Domicilio = req.Receptor.Domicilio.Trim() };
        if (original?.Tipo == 3)
        {
            if (receptor != originalData!.Receptor || req.ClienteId != original.ClienteId ||
                !items.SequenceEqual(originalData.Items)) throw new FiscalException("La NC conserva el receptor y los ítems originales.");
        }
        var emisor = originalData?.Emisor ?? config.Emisor(config.EmisorActivo, config.Ambiente);
        var c = new ComprobanteFiscal {
            Origen = "libre", UsuarioId = user, ClienteId = req.ClienteId, Fecha = req.Fecha,
            EmisorId = emisor.Id, CuitEmisor = emisor.Cuit, PuntoVenta = emisor.PuntoVenta,
            Ambiente = original?.Ambiente ?? config.Ambiente, Tipo = original?.Tipo == 3 ? 3 : 1,
            RevisionOrigenId = original?.Id, AccionRevision = req.Accion,
            HuellaVenta = original is null ? "" : LibreVersion(original)
        };
        SetLibreData(c, new(emisor, receptor, items, req.Observaciones?.Trim(), req.Emision));
        db.ComprobantesFiscales.Add(c);
        await db.SaveChangesAsync(ct);
        return c;
    }

    private static string LibreVersion(ComprobanteFiscal c) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(FiscalRules.Serialize(new { c.DatosJson, c.Fecha, c.ClienteId, c.Estado }))));

    public async Task<ComprobanteFiscal> ConfirmarLibreAsync(ConfirmarLibreRequest req, Guid user, CancellationToken ct)
    {
        if (req.OperacionId == Guid.Empty) throw new FiscalException("Falta el identificador de operación.");
        await using var operationGate = new FiscalLock(db, FiscalRules.LockKey("libre-operacion:" + req.OperacionId));
        if (!await operationGate.TryAcquireAsync(ct)) throw new FiscalException("La confirmación está en curso. Volvé a consultar.");
        var existing = await db.ComprobantesFiscales.SingleOrDefaultAsync(c => c.OperacionLibreId == req.OperacionId, ct);
        if (existing is not null)
        {
            if (existing.Id != req.RevisionId || existing.UsuarioId != user) throw new FiscalException("El identificador de operación ya fue utilizado.");
            return existing.AccionRevision == "corregir" ? await db.ComprobantesFiscales.SingleAsync(c => c.Id == existing.RevisionOrigenId, ct) : existing;
        }
        var revision = await db.ComprobantesFiscales.Include(c => c.RenglonesLibres).SingleOrDefaultAsync(c => c.Id == req.RevisionId, ct)
            ?? throw new FiscalException("Revisión inexistente.");
        await using var gate = new FiscalLock(db, FiscalRules.LockKey($"{revision.Ambiente}:{revision.CuitEmisor}:{revision.PuntoVenta}:{revision.Tipo}"));
        if (!await gate.TryAcquireAsync(ct)) throw new FiscalException("Hay una emisión en curso. Volvé a confirmar.");
        await db.Entry(revision).ReloadAsync(ct);
        if (revision.Origen != "libre" || revision.UsuarioId != user || revision.Estado != "borrador" || revision.FechaCreacion < DateTime.UtcNow.AddHours(-24))
            throw new FiscalException("La revisión venció o ya fue utilizada. Revisá nuevamente.");
        var data = FiscalRules.Deserialize<DatosFiscales>(revision.DatosJson);
        FiscalRules.ValidateDate(revision.Fecha, data.Emision?.Concepto ?? 1);
        FiscalRules.ValidateEmision(data.Emision, revision.Fecha, revision.Tipo);
        if (data.Emisor != config.Emisor(revision.EmisorId, revision.Ambiente) ||
            (revision.RevisionOrigenId is null && (revision.EmisorId != config.EmisorActivo || revision.Ambiente != config.Ambiente)))
            throw new FiscalException("Cambió la configuración fiscal. Revisá nuevamente.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var target = revision;
        if (revision.RevisionOrigenId.HasValue)
        {
            var original = await db.ComprobantesFiscales.Include(c => c.RenglonesLibres).SingleAsync(c => c.Id == revision.RevisionOrigenId, ct);
            await db.Entry(original).ReloadAsync(ct);
            await ValidateLibreAction(original, revision.AccionRevision, ct);
            if (revision.HuellaVenta != LibreVersion(original)) throw new FiscalException("El comprobante cambió. Revisá nuevamente.");
            if (revision.AccionRevision == "corregir")
            {
                db.IntentosFiscales.Add(new() { ComprobanteFiscalId = original.Id, Resultado = "correccion", Detalle = FiscalRules.Serialize(new { usuarioId = user, anterior = Map(original), revisionId = revision.Id }) });
                SetLibreData(original, data); original.Fecha = revision.Fecha; original.ClienteId = revision.ClienteId;
                target = original; revision.Estado = "revision_aplicada";
            }
            else revision.ReemplazaId = original.Id;
        }
        revision.OperacionLibreId = req.OperacionId;
        target.ConfirmadoEn = DateTime.UtcNow; target.Estado = "pendiente"; target.ProximoIntento = DateTime.UtcNow; target.UltimoError = null;
        db.IntentosFiscales.Add(new() { ComprobanteFiscalId = target.Id, Resultado = "confirmacion", Detalle = $"Confirmado por {user}; revisión {revision.Id}" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return target;
    }
}
