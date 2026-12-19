using KimarApi.Controllers;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace KimarApi.Tests;

[TestClass]
public class DeudaPescadoritaTests
{
    [TestMethod]
    public async Task VistaPreviaConflictoCargaYReintento()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Nombre == "PESCADORITA");
        if (cliente == null)
        {
            cliente = f.Cliente;
            cliente.Nombre = "PESCADORITA";
        }
        cliente.Cuit = "30-71144282-7";
        cliente.DiasPlazoPago = 7;
        await db.SaveChangesAsync();
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,
            "../../../../scripts/DeudaPescadorita2026.sql"));
        var aplicar = script.Replace("boolean := false;", "boolean := true;")
            .Replace("email_responsable constant text := ''", "email_responsable constant text := 'test@example.invalid'");
        await db.Database.ExecuteSqlRawAsync(script);
        Assert.AreEqual(0, await db.Cobranzas.CountAsync());
        var choque = new Cobranza { ClienteId = cliente.Id, FacturaExterna = "2265", Monto = 1, Fecha = new(2026,12,14) };
        db.Cobranzas.Add(choque);
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsExceptionAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(aplicar));
        StringAssert.Contains(error.MessageText, "2265");
        Assert.AreEqual(1, await db.Cobranzas.CountAsync());
        db.Cobranzas.Remove(choque);
        f.Cliente = cliente;
        f.Venta.Cliente = cliente;
        f.AddPago(40m);
        await db.SaveChangesAsync();
        var previaId = (await db.Cobranzas.SingleAsync()).Id;
        var pagoId = (await db.PagosCliente.SingleAsync()).Id;
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlRawAsync(aplicar);
        await db.Database.ExecuteSqlRawAsync(aplicar);
        var previa = await db.Cobranzas.Include(c => c.Imputaciones).SingleAsync(c => c.Id == previaId);
        Assert.AreEqual(cliente.Id, previa.ClienteId);
        Assert.AreEqual(f.Venta.Id, previa.VentaId);
        Assert.AreEqual(121m, previa.Monto);
        Assert.AreEqual(pagoId, previa.Imputaciones.Single().PagoId);
        Assert.AreEqual(40m, (await db.PagosCliente.SingleAsync(p => p.Id == pagoId)).Monto);
        Assert.AreEqual(81m, CobranzaRules.Saldo(previa));
        var filas = await db.Cobranzas.Where(c => c.Id != previaId).OrderBy(c => c.FechaOperacion).ToListAsync();
        Assert.AreEqual(24, filas.Count);
        Assert.AreEqual(13298505m, filas.Take(13).Sum(c=>c.Monto));
        Assert.AreEqual(12033450m, filas.Skip(13).Sum(c=>c.Monto));
        Assert.AreEqual(24, await db.RevisionesDeuda.CountAsync(r=>r.UsuarioId==f.User));
        Assert.AreEqual(1, await db.PagosCliente.CountAsync());
        Assert.AreEqual("2202", filas[12].FacturaExterna);
        foreach (var c in filas)
        {
            var datos = FiscalRules.Deserialize<CargaDeuda>(c.DetalleExterno!);
            Assert.AreEqual(c.FechaOperacion!.Value.AddDays(7), c.Fecha);
            Assert.AreEqual(c.FacturaExterna, datos.Factura);
            Assert.AreEqual(c.Observaciones, datos.Observaciones);
            Assert.AreEqual(c.Monto, datos.Total);
            Assert.AreEqual(0, datos.Historicos.Count);
            Assert.AreEqual(0, datos.Items.Count);
            Assert.IsNull(c.VentaId);
            Assert.IsNull(c.FacturaLibreId);
        }
    }
}
