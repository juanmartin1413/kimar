using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using KimarApi.Controllers;
using KimarApi.Models.Entities;
using KimarApi.Services.Facturacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using System.Text.Json;

namespace KimarApi.Tests;

[TestClass]
public class CuentasExcelTests
{
    private static string Script(string nombre) => File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "../../../../scripts", nombre));

    private static string Sql()
    {
        using var stream = typeof(KimarApi.Migrations.ImportarCuentasExcel).Assembly
            .GetManifestResourceStream("KimarApi.Data.Seed.cuentas-excel-2026.sql")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [TestMethod]
    public async Task MigracionConciliadaSinDuplicar()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261219160000_ImportarDeudasDiciembre");
        var clientes = new HashSet<Guid>();
        var sql = Sql();
        foreach (System.Text.RegularExpressions.Match fila in System.Text.RegularExpressions.Regex.Matches(sql,
            @"\(\d+,\d+,'[^']+','([^']+)','([^']+)','[^']+',[^,]+,[^,]+,([^,]+),(\d+),.*?,(NULL|DATE '[^']+')\)"))
        {
            var id = Guid.Parse(fila.Groups[1].Value);
            if (clientes.Add(id))
                db.Clientes.Add(new Cliente { Id = id, Nombre = fila.Groups[2].Value, DiasPlazoPago = 7 });
            if (fila.Groups[5].Value == "NULL") continue;
            db.ComprobantesFiscales.Add(new ComprobanteFiscal {
                ClienteId = id, UsuarioId = f.User, Origen = "libre", Ambiente = "production",
                Estado = "autorizado", PuntoVenta = 2, Numero = long.Parse(fila.Groups[3].Value.Trim('\'')),
                Fecha = DateOnly.ParseExact(fila.Groups[5].Value.Substring(6,10),"yyyy-MM-dd"),
                Total = decimal.Parse(fila.Groups[4].Value), Cae = "12345678901234"
            });
        }
        await db.SaveChangesAsync();
        await migrator.MigrateAsync();
        await db.Database.OpenConnectionAsync();
        var con = (NpgsqlConnection)db.Database.GetDbConnection();
        await new NpgsqlCommand(sql,con).ExecuteNonQueryAsync();
        var deudas = await db.Cobranzas.ToListAsync();
        Assert.AreEqual(99, deudas.Count);
        Assert.AreEqual(85084270m, deudas.Sum(c => c.Monto));
        Assert.AreEqual(12, deudas.Count(c => c.FacturaLibreId != null && c.FacturaExterna == null));
        Assert.AreEqual(12, await db.ComprobantesFiscales.CountAsync(x => x.Cae == "12345678901234"));
        Assert.AreEqual(99, await db.RevisionesDeuda.CountAsync());
        Assert.AreEqual(0, await db.PagosCliente.CountAsync());
        foreach (var c in deudas)
        {
            var d = FiscalRules.Deserialize<CargaDeuda>(c.DetalleExterno!);
            Assert.AreEqual(c.Monto,d.Total);
            Assert.AreEqual(c.FacturaLibreId,d.FacturaId);
            Assert.IsTrue(d.Vencimiento >= d.FechaOperacion);
            Assert.AreEqual(d.Total,d.Items.Sum(i=>i.Precio*i.Cantidad)*(d.Factura==null && d.FacturaId==null?1m:1.21m),d.Observaciones);
        }
        Assert.AreEqual(new DateOnly(2026,12,22),deudas.Single(c=>c.RemitoExterno=="638").Fecha);
        Assert.AreEqual(7560000m,deudas.Single(c=>c.RemitoExterno=="4931").Monto);
        Assert.AreEqual(new DateOnly(2026,12,12),deudas.Single(c=>c.RemitoExterno=="2724").Fecha);
    }

    [TestMethod]
    public async Task CruceSoloLecturaYSaldosPrevios()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        f.Cliente.Nombre = "Fabric - Honorio";
        f.Venta.FechaEntrega = new(2026,12,18);
        f.Venta.Total = 256500;
        f.Venta.NroRemito = "00002-00000006";
        f.AddPago(100000);
        await db.SaveChangesAsync();
        await db.Database.OpenConnectionAsync();
        var con = (NpgsqlConnection)db.Database.GetDbConnection();
        await using (var tx = await con.BeginTransactionAsync())
        {
            await new NpgsqlCommand("SET TRANSACTION READ ONLY",con,tx).ExecuteNonQueryAsync();
            var result = await new NpgsqlCommand(Script("RevisarCuentasExcel.sql"),con,tx).ExecuteScalarAsync();
            using var json = JsonDocument.Parse((string)result!);
            Assert.AreEqual(1,json.RootElement.GetProperty("fichas").GetArrayLength());
            Assert.IsTrue(json.RootElement.GetProperty("coincidencias").EnumerateArray()
                .Any(x=>x.GetProperty("hoja").GetInt32()==1 && x.GetProperty("fila").GetInt32()==3));
            await tx.RollbackAsync();
        }
        var sql = Sql();
        await new NpgsqlCommand(sql,con).ExecuteNonQueryAsync();
        Assert.AreEqual(1,await db.Cobranzas.CountAsync());
        var ensayo = sql.Replace("6f30f93b-d827-4f40-8956-3b846e119500", f.Cliente.Id.ToString());
        // Venta registrada después de exportar, con remito normalizado y pago parcial.
        f.Venta.NroRemito = "00002-00005008";
        await db.SaveChangesAsync();
        await new NpgsqlCommand(ensayo,con).ExecuteNonQueryAsync();
        Assert.AreEqual(1, await db.Cobranzas.CountAsync());
        f.Venta.NroRemito = "00002-00000006";
        await db.SaveChangesAsync();
        await new NpgsqlCommand(ensayo,con).ExecuteNonQueryAsync();
        await new NpgsqlCommand(ensayo,con).ExecuteNonQueryAsync();
        Assert.AreEqual(2,await db.Cobranzas.CountAsync());
        var deuda = await db.Cobranzas.SingleAsync(x=>x.VentaId==null);
        Assert.AreEqual(207200m,deuda.Monto);
        Assert.AreEqual("5008",deuda.RemitoExterno);
        Assert.AreEqual(new DateOnly(2026,12,22),deuda.Fecha);
        var datos = FiscalRules.Deserialize<CargaDeuda>(deuda.DetalleExterno!);
        Assert.AreEqual(14m,datos.Items.Single().Cantidad);
        Assert.AreEqual(100000m,(await db.PagosCliente.SingleAsync()).Monto);
        Assert.AreEqual(1,await db.RevisionesDeuda.CountAsync());
    }

    [TestMethod]
    public async Task Remito13ConservaVentaYCobranza()
    {
        await using var f = await Fixture.Create();
        var db = f.Db;
        var maipu = new Cliente { Id = Guid.Parse("c4fb6627-81db-4a9f-96f8-f2a4af396ae6"), Nombre = "Sushi Boom - Maipu" };
        var destino = new Cliente { Id = Guid.Parse("ebdec75c-3190-4c7c-84d8-961565b36784"), Nombre = "Sushi Boom - Caballito" };
        db.AddRange(maipu, destino);
        var v = f.Venta;
        v.Cliente = maipu;
        v.Total = 370000;
        v.FechaEntrega = new(2026,12,18);
        v.NroRemito = "00002-00000013";
        v.EmitirFactura = false;
        var c = new Cobranza { Venta = v, Cliente = maipu, Monto = v.Total, Fecha = v.FechaEntrega.AddDays(15) };
        db.Add(c);
        await db.SaveChangesAsync();
        await db.Database.OpenConnectionAsync();
        var con = (NpgsqlConnection)db.Database.GetDbConnection();
        var result = await new NpgsqlCommand(Script("RevisarCuentasExcel.sql"),con).ExecuteScalarAsync();
        using var json = JsonDocument.Parse((string)result!);
        var remito = json.RootElement.GetProperty("remito13").EnumerateArray().Single();
        Assert.AreEqual(v.Id, remito.GetProperty("venta").GetGuid());
        Assert.AreEqual(c.Id, remito.GetProperty("cobranzas")[0].GetProperty("id").GetGuid());

        var sql = Sql();
        var movimiento = sql.Substring(sql.IndexOf("DO $remito$",StringComparison.Ordinal))
            .Replace("2bdd1814-8523-4c66-bfe5-311ba5be9043",v.Id.ToString())
            .Replace("06dff850-6b16-4612-822c-c5725a1a826b",c.Id.ToString());
        c.PagadoHistorico = 1;
        await db.SaveChangesAsync();
        await new NpgsqlCommand(movimiento,con).ExecuteNonQueryAsync();
        Assert.AreEqual(maipu.Id, (await db.Ventas.AsNoTracking().SingleAsync()).ClienteId);
        c.PagadoHistorico = 0;
        await db.SaveChangesAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            db.Add(Fixture.Document(v.Id, maipu.Id));
            await db.SaveChangesAsync();
            await new NpgsqlCommand(movimiento,con).ExecuteNonQueryAsync();
            Assert.AreEqual(maipu.Id, (await db.Cobranzas.AsNoTracking().SingleAsync()).ClienteId);
            await tx.RollbackAsync();
        }
        db.ChangeTracker.Clear();
        await new NpgsqlCommand(movimiento,con).ExecuteNonQueryAsync();
        await new NpgsqlCommand(movimiento,con).ExecuteNonQueryAsync();
        var venta = await db.Ventas.Include(x => x.Cobranzas).SingleAsync();
        Assert.AreEqual(v.Id,venta.Id);
        Assert.AreEqual(v.NroRemito,venta.NroRemito);
        Assert.AreEqual(destino.Id,venta.ClienteId);
        Assert.IsNull(venta.PedidoId);
        Assert.AreEqual(destino.Id,venta.Cobranzas.Single().ClienteId);
        Assert.AreEqual(c.Id,venta.Cobranzas.Single().Id);
        Assert.AreEqual(c.Fecha,venta.Cobranzas.Single().Fecha);
        Assert.AreEqual(370000m,await db.Cobranzas.SumAsync(x => x.Monto));
    }
}
