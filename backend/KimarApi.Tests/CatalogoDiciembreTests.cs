using KimarApi.Data.Seed;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class CatalogoDiciembreTests
{
    [TestMethod]
    public async Task ActualizacionConservaVentaStockYCalidadesDelProductoRenombrado()
    {
        await using var f = await Fixture.Create();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261216171645_DireccionesEntregaCliente");

        var tubo = new Producto { Nombre = "Tubo de Calamar - IQF - Moraira", PrecioKg = 15500, Orden = 7 };
        var calidad = new Calidad { Producto = tubo, Nombre = "Seco" };
        var item = new ItemVenta { Venta = f.Venta, Producto = tubo, Calidad = calidad,
            Descripcion = tubo.Nombre, Cantidad = 1, PrecioUnitario = 15500, Subtotal = 15500 };
        var stock = new StockPorProducto { Producto = tubo, Calidad = calidad, Cantidad = 12 };
        var iberconsa = new Producto { Nombre = "Tubo de Calamar - Origen Iberconsa", PrecioKg = 18500 };
        var salmon = new Producto { Nombre = "Salmón Ahumado", Unidad = "kg" };
        var merluza = new Producto { Nombre = "Filet de Merluza Negra" };
        var pescaBlanca = new Producto { Nombre = "Filet Pesca Blanca del día" };
        f.Db.AddRange(item, stock, iberconsa, salmon, merluza, pescaBlanca);
        await f.Db.SaveChangesAsync();
        await migrator.MigrateAsync("20261216223000_OrdenCatalogoDiciembre");
        f.Db.ChangeTracker.Clear();

        var actualizado = await f.Db.Productos.SingleAsync(p => p.Nombre == "Tubo de Calamar - IQF - KIMAR");
        Assert.AreEqual(tubo.Id, actualizado.Id);
        Assert.AreEqual(16500m, actualizado.PrecioKg);
        Assert.AreEqual(2, actualizado.Orden);
        var historico = await f.Db.ItemsVenta.SingleAsync(i => i.Id == item.Id);
        Assert.AreEqual(tubo.Id, historico.ProductoId);
        Assert.AreEqual(calidad.Id, historico.CalidadId);
        Assert.AreEqual("Tubo de Calamar - IQF - Moraira", historico.Descripcion);
        Assert.AreEqual(15500m, historico.PrecioUnitario);
        Assert.AreEqual(15500m, historico.Subtotal);
        Assert.AreEqual(12m, (await f.Db.StockPorProducto.SingleAsync(s => s.Id == stock.Id)).Cantidad);
        Assert.AreEqual(3, await f.Db.Calidades.CountAsync(c => c.ProductoId == tubo.Id));
        Assert.AreEqual(10800m, (await f.Db.Productos.SingleAsync(p => p.Nombre == "Anillas de Calamar partidas")).PrecioKg);
        Assert.AreEqual(39, await f.Db.Productos.CountAsync());
        Assert.AreEqual(11, await f.Db.Productos.CountAsync(p => p.PrecioKg == 0));
        Assert.AreEqual(iberconsa.Id, (await f.Db.Productos.SingleAsync(p => p.Nombre == "Tubo de Calamar M - Origen Iberconsa")).Id);
        var sobres = await f.Db.Productos.SingleAsync(p => p.Unidad == "unidad");
        Assert.AreEqual(salmon.Id, sobres.Id);
        Assert.AreEqual("Salmon ahumado en sobres (250 gr c/u)", sobres.Nombre);
        Assert.IsFalse(await f.Db.Productos.AnyAsync(p => p.Id == merluza.Id || p.Id == pescaBlanca.Id));

        var trucha = await f.Db.Productos.SingleAsync(p => p.Nombre == "Filet de Trucha");
        Assert.AreEqual(0m, trucha.PrecioKg);
        trucha.PrecioKg = 27000;
        await f.Db.SaveChangesAsync();
        await migrator.MigrateAsync("20261216223000_OrdenCatalogoDiciembre");
        await SeedData.InitializeAsync(f.Db);
        await f.Db.Entry(trucha).ReloadAsync();
        Assert.AreEqual(27000m, trucha.PrecioKg);
    }

    [DataTestMethod]
    [DataRow("Filet de Merluza Negra")]
    [DataRow("Salmón Ahumado")]
    public async Task RechazaBajaOCambioDeUnidadSiApareceUsoPrevio(string nombre)
    {
        await using var f = await Fixture.Create();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261216171645_DireccionesEntregaCliente");
        var producto = new Producto { Nombre = nombre, PrecioKg = 78000 };
        f.Db.ItemsVenta.Add(new ItemVenta { Producto = producto, Venta = f.Venta, Descripcion = nombre, Cantidad = 1 });
        await f.Db.SaveChangesAsync();
        var error = await Assert.ThrowsExceptionAsync<Npgsql.PostgresException>(() => migrator.MigrateAsync());
        StringAssert.Contains(error.MessageText, "tiene vínculos");
        Assert.AreEqual(1, await f.Db.Productos.CountAsync());
        await f.Db.Entry(producto).ReloadAsync();
        Assert.AreEqual(78000m, producto.PrecioKg);
        Assert.AreEqual("kg", producto.Unidad);
    }
}
