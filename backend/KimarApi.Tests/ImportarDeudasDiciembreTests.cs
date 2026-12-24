using KimarApi.Controllers;
using KimarApi.Models.Entities;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class ImportarDeudasDiciembreTests
{
    private const string Anterior = "20261219140116_DeudasYGrupos";

    private static async Task<Cliente[]> Preparar(Fixture f)
    {
        await f.Db.GetService<IMigrator>().MigrateAsync(Anterior);
        var clientes = new[] {
            new Cliente { Nombre = "PESCADORITA", Cuit = "30-71144282-7" },
            new Cliente { Nombre = "BODEGÓN DEL SUD" },
            new Cliente { Nombre = "Descamisado" },
            new Cliente { Nombre = "Negrita Restó", DiasPlazoPago = 7 },
            new Cliente { Nombre = "Foodie" }
        };
        f.Db.Clientes.AddRange(clientes);
        await f.Db.SaveChangesAsync();
        return clientes;
    }

    [TestMethod]
    public async Task ImportaLasDosPlanillasSinDuplicarAlReiniciarNiReaplicar()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var clientes = await Preparar(f);
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        var filas = await db.Cobranzas.ToListAsync();
        Assert.AreEqual(30, filas.Count);
        Assert.AreEqual(26863455m, filas.Sum(c => c.Monto));
        Assert.AreEqual(24, filas.Count(c => c.ClienteId == clientes[0].Id));
        Assert.AreEqual("2202", filas.Single(c => c.FechaOperacion == new DateOnly(2026,11,30)).FacturaExterna);
        var tubos = filas.Where(c => c.ClienteId != clientes[0].Id).ToList();
        Assert.AreEqual(1531500m, tubos.Sum(c => c.Monto));
        Assert.AreEqual(232500m, tubos.Single(c => c.ClienteId == clientes[1].Id).Monto);
        Assert.AreEqual(330000m, tubos.Single(c => c.ClienteId == clientes[2].Id).Monto);
        Assert.AreEqual(495000m, tubos.Where(c => c.ClienteId == clientes[4].Id).Sum(c => c.Monto));
        Assert.AreEqual(2, tubos.Count(c => c.ClienteId == clientes[3].Id && c.Monto == 237000m));
        foreach (var c in tubos)
        {
            var datos = FiscalRules.Deserialize<CargaDeuda>(c.DetalleExterno!);
            var item = datos.Items.Single();
            Assert.AreEqual("Tubo de calamar", item.Descripcion);
            Assert.AreEqual("kg", item.Unidad);
            Assert.AreEqual(c.Monto, item.Cantidad * item.Precio);
            Assert.AreEqual(c.FechaOperacion!.Value.AddDays(clientes.Single(x => x.Id == c.ClienteId).DiasPlazoPago), c.Fecha);
            Assert.IsNull(c.FacturaExterna);
            Assert.IsNull(c.RemitoExterno);
            Assert.IsNull(c.VentaId);
            Assert.IsNull(c.FacturaLibreId);
        }
        await db.GetService<IMigrator>().MigrateAsync(Anterior);
        await db.Database.MigrateAsync();
        Assert.AreEqual(30, await db.Cobranzas.CountAsync());
        Assert.AreEqual(30, await db.RevisionesDeuda.CountAsync());
        Assert.AreEqual(0, await db.PagosCliente.CountAsync());
        Assert.AreEqual(1, await db.Ventas.CountAsync());
        Assert.AreEqual(0, await db.ComprobantesFiscales.CountAsync());
    }

    [TestMethod]
    public async Task ConservaPescadoritaYVentaParcialDeNegritaSinOmitirLaOtraFecha()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var clientes = await Preparar(f);
        var manual = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,
            "../../../../scripts/DeudaPescadorita2026.sql"));
        await db.Database.ExecuteSqlRawAsync(manual.Replace("boolean := false;", "boolean := true;")
            .Replace("email_responsable constant text := ''", "email_responsable constant text := 'test@example.invalid'"));
        f.Cliente = clientes[3];
        f.Venta.Cliente = f.Cliente;
        f.Venta.FechaEntrega = new(2026,12,18);
        f.Venta.Total = 237000m;
        // Esta base aún no tiene AnuladoEn ni DuplicadoConfirmado del modelo actual.
        var pagoId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PagosCliente"
                ("Id", "OperacionId", "ClienteId", "UsuarioId", "Fecha", "Monto", "FormaPago", "Huella", "FechaCreacion")
            VALUES ({pagoId}, {Guid.NewGuid()}, {f.Cliente.Id}, {f.User}, {FiscalRules.Hoy}, 37000, 'efectivo', '', now())
            """);
        var compromiso = new Cobranza { Venta = f.Venta, Cliente = f.Cliente, Monto = f.Venta.Total, Fecha = FiscalRules.Hoy };
        db.Add(new ImputacionPago { PagoId = pagoId, Cobranza = compromiso, Monto = 37000m });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await db.Database.MigrateAsync();
        Assert.AreEqual(24, await db.RevisionesDeuda.CountAsync(r => r.UsuarioId == f.User));
        Assert.AreEqual(5, await db.RevisionesDeuda.CountAsync(r => r.UsuarioId == Guid.Empty));
        var locales = await db.Cobranzas.Include(c => c.Imputaciones)
            .Where(c => c.ClienteId == clientes[3].Id).ToListAsync();
        Assert.AreEqual(2, locales.Count);
        Assert.AreEqual(200000m, CobranzaRules.Saldo(locales.Single(c => c.VentaId == f.Venta.Id)));
        var nueva = locales.Single(c => c.VentaId == null);
        Assert.AreEqual(new DateOnly(2026,12,11), nueva.FechaOperacion);
        Assert.AreEqual(new DateOnly(2026,12,18), nueva.Fecha);
        Assert.AreEqual(37000m, (await db.PagosCliente.SingleAsync()).Monto);
    }
}
