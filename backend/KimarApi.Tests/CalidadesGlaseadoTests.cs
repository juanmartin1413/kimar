using KimarApi.Controllers;
using KimarApi.Models.DTOs;
using KimarApi.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class CalidadesGlaseadoTests
{
    [TestMethod]
    public async Task ActualizarCatalogoConservaCalidadesManualesYSaldoSinClasificar()
    {
        await using var f = await Fixture.Create();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261215203839_AmpliarEmailCliente");
        var producto = new Producto { Nombre = "Anillas de Calamar" };
        var seco = new Calidad { Producto = producto, Nombre = " seco ", Activo = false };
        f.Db.Add(seco);
        f.Db.Add(new StockPorProducto { Producto = producto, Cantidad = 14 });
        f.Db.Add(new Producto { Nombre = "Calamar Entero" });
        await f.Db.SaveChangesAsync();
        await migrator.MigrateAsync("20261216000100_CargarCalidadesGlaseado");

        var calidades = await f.Db.Calidades.AsNoTracking().ToListAsync();
        CollectionAssert.AreEquivalent(new[] { " seco ", "De 4 a 5", "De 3.5 a 5" },
            calidades.Select(c => c.Nombre).ToArray());
        Assert.IsFalse(calidades.Single(c => c.Id == seco.Id).Activo);
        var stock = new StockController(f.Db, null!);
        var filas = (IEnumerable<StockActualDto>)((OkObjectResult)await stock.GetActual()).Value!;
        Assert.AreEqual(14m, filas.Single(s => s.ProductoId == producto.Id && s.CalidadId == null).Cantidad);
        var auditoria = (IEnumerable<AuditoriaDto>)((OkObjectResult)await stock.GetAuditoria()).Value!;
        Assert.AreEqual(14m, auditoria.Single(s => s.ProductoId == producto.Id && s.CalidadId == null).StockTeorico);
    }
}
