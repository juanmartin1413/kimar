using KimarApi.Data.Seed;
using KimarApi.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KimarApi.Tests;

[TestClass]
public class ClientesSeedTests
{
    [TestMethod]
    public async Task ActualizaLaCarteraSinDuplicarSucursalesNiAlterarVentas()
    {
        await using var f = await Fixture.Create();
        var migrator = f.Db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261216223000_OrdenCatalogoDiciembre");
        var marcos = new Vendedor { Nombre = "Marcos" };
        var luciano = new Vendedor { Nombre = "Luciano" };
        var manolo = new Vendedor { Nombre = "Manolo" };
        var seed = ClientesSeed.GetAll(marcos.Id, luciano.Id, manolo.Id).ToList();
        var maschwitz = seed.Single(c => c.Nombre == "Sushi Club - Maswitch");
        maschwitz.Nombre = "SUSHICLUB - MASWICHTZ";
        // Una sucursal del PDF ya tiene una venta y datos actualizados por administración.
        f.Cliente.Nombre = "Hormiga Negra - Almagro";
        f.Cliente.Cuit = "30-00000000-1";
        f.Cliente.RazonSocial = "Sociedad registrada";
        f.Cliente.DiasPlazoPago = 30;
        var externo = new Cliente { Nombre = "Cliente fuera de la planilla", RequiereFactura = true };
        var luigi = new Cliente { Nombre = "Pescadería Luigi", Email = "luigi@example.invalid" };
        f.Db.AddRange(marcos, luciano, manolo, luigi, externo);
        f.Db.AddRange(seed.Where(c => c.Nombre != f.Cliente.Nombre));
        await f.Db.SaveChangesAsync();
        var conflicto = await Assert.ThrowsExceptionAsync<Npgsql.PostgresException>(() => migrator.MigrateAsync());
        StringAssert.Contains(conflicto.MessageText, "CUIT");
        Assert.IsFalse(await f.Db.Clientes.AnyAsync(c => c.Nombre == "El Pibe Dorrego" && c.RequiereFactura));
        f.Cliente.Cuit = null;
        await f.Db.SaveChangesAsync();
        await migrator.MigrateAsync();
        f.Db.ChangeTracker.Clear();

        var fichas = await f.Db.Clientes.ToListAsync();
        Assert.AreEqual(75, fichas.Count);
        Assert.IsTrue(fichas.Single(c => c.Id == maschwitz.Id && c.Nombre == maschwitz.Nombre).RequiereFactura);
        Assert.IsTrue(fichas.Where(c => c.Id != f.Cliente.Id).All(c => c.RazonSocial == c.Nombre));
        Assert.AreEqual(25, fichas.Count(c => c.Id != externo.Id && c.RequiereFactura));
        Assert.IsTrue(fichas.Single(c => c.Id == externo.Id).RequiereFactura);
        var almagro = fichas.Single(c => c.Id == f.Cliente.Id);
        Assert.IsTrue(almagro.RequiereFactura);
        Assert.AreEqual("30717969193", almagro.Cuit);
        Assert.AreEqual("Sociedad registrada", almagro.RazonSocial);
        Assert.AreEqual(30, almagro.DiasPlazoPago);
        Assert.AreEqual(almagro.Id, (await f.Db.Ventas.SingleAsync(v => v.Id == f.Venta.Id)).ClienteId);
        Assert.AreEqual(2, fichas.Count(c => c.Cuit == "30716079976"));
        Assert.AreEqual("luigi@example.invalid", fichas.Single(c => c.Id == luigi.Id).Email);
        Assert.AreEqual(luciano.Id, fichas.Single(c => c.Id == luigi.Id).VendedorId);
        Assert.AreEqual(manolo.Id, fichas.Single(c => c.Nombre == "PESCADORITA").VendedorId);
        Assert.AreEqual(marcos.Id, fichas.Single(c => c.Nombre == "GOGO").VendedorId);
    }

    [TestMethod]
    public void PlanillaReemplazaCarteraAnteriorYAsignaVendedores()
    {
        var marcos = Guid.NewGuid(); var luciano = Guid.NewGuid(); var manolo = Guid.NewGuid();
        var clientes = ClientesSeed.GetAll(marcos, luciano, manolo).ToArray();
        Assert.AreEqual(63, clientes.Length);
        Assert.AreEqual(63, clientes.Select(c => c.Nombre).Distinct().Count());
        Assert.AreEqual(27, clientes.Count(c => c.VendedorId == luciano));
        Assert.AreEqual(24, clientes.Count(c => c.VendedorId == marcos));
        Assert.AreEqual(12, clientes.Count(c => c.VendedorId == manolo));
        Assert.IsFalse(clientes.Any(c => new[] { "Chirola", "Iñaki", "Ultramarino" }.Contains(c.Nombre)));
        Assert.IsTrue(clientes.Any(c => c.Nombre == "Teresa - Mercado Central"));
        Assert.IsTrue(clientes.All(c => c.Activo && c.DiasPlazoPago == 15));
        Assert.AreEqual(1, clientes.Single(c => c.Nombre == "Fabric - Olazábal").CondicionIva);
        Assert.IsTrue(clientes.Where(c => !string.IsNullOrWhiteSpace(c.Cuit)).All(c => c.CondicionIva == 1));
        Assert.IsTrue(clientes.Where(c => string.IsNullOrWhiteSpace(c.Cuit)).All(c => c.CondicionIva is null));
    }

    [TestMethod]
    public void ConservaAlturasCompuestasReferenciasYAcentosSinInventarDatos()
    {
        var clientes = ClientesSeed.GetAll(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()).ToDictionary(c => c.Nombre);
        var fabric = clientes["Fabric - Peñaloza"];
        Assert.AreEqual("Rosario Vera Peñaloza", fabric.Calle);
        Assert.AreEqual("475/485", fabric.Altura);
        Assert.AreEqual("C1107", fabric.CodigoPostal);
        var fish = clientes["The Fish Company"];
        Assert.IsNull(fish.Altura);
        Assert.AreEqual("B1629", fish.CodigoPostal);
        StringAssert.Contains(fish.Calle!, "47.5");
        StringAssert.Contains(fish.Calle!, "Local 3");
        Assert.IsNull(clientes["La Toscana"].Altura);
        Assert.IsNull(clientes["Martín Bouquet"].Calle);
        Assert.IsNull(clientes["Eduardo Gazzo"].Cuit);
        Assert.AreEqual("chnolivos@gmail.com", clientes["Hormiga Negra - Olivos"].Email);
    }
}
