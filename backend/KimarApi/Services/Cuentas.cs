using KimarApi.Data;
using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;

namespace KimarApi.Services;

public static class Cuentas
{
    public static async Task<List<Cobranza>> Deudas(KimarDbContext db, Guid? cliente, Guid? grupo)
    {
        var q = db.Cobranzas.Include(c => c.Cliente).Include(c => c.FacturaLibre)
            .Include(c => c.Venta).Include(c => c.Imputaciones)
            .Where(c => c.Estado != "cancelado" &&
                (c.VentaId == null || c.Venta!.AnuladaEn == null && c.Venta.CreditoAplicado == 0));
        if (grupo.HasValue)
        {
            var miembros = db.MiembrosCobranza.Where(m => m.GrupoCobranzaId == grupo && m.Hasta == null);
            if (!await miembros.AnyAsync()) throw new FiscalException("Grupo no disponible.");
            q = q.Where(c => miembros.Any(m => m.ClienteId == c.ClienteId));
        }
        else q = q.Where(c => c.ClienteId == cliente);
        return await q.ToListAsync();
    }

    public static async Task ActualizarFactura(KimarDbContext db, ComprobanteFiscal f, CancellationToken ct)
    {
        var anterior = f.Tipo == 3 ? f.ComprobanteOrigenId : f.ReemplazaId;
        if (f.Origen != "libre" || anterior == null || f.Ambiente != "production") return;
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE \"Cobranzas\" IN SHARE ROW EXCLUSIVE MODE", ct);
        var deuda = await db.Cobranzas.Include(c => c.Imputaciones).SingleOrDefaultAsync(c => c.FacturaLibreId == anterior, ct);
        if (deuda == null) return;
        if (f.Tipo == 1)
        {
            // Una corrección fiscal conserva el acuerdo comercial y sus pagos.
            deuda.FacturaLibreId = f.Id;
        }
        else if (f.EfectoComercial == "anular_factura")
        {
            deuda.Estado = "cancelado";
            foreach (var i in deuda.Imputaciones.Where(i => i.RevertidaEn == null)) i.RevertidaEn = DateTime.UtcNow;
        }
    }
}
