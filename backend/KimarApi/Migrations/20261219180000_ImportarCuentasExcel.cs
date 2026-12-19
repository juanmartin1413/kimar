using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261219180000_ImportarCuentasExcel")]
public class ImportarCuentasExcel : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(ImportarCuentasExcel).Assembly.GetManifestResourceStream(
            "KimarApi.Data.Seed.cuentas-excel-2026.sql")
            ?? throw new InvalidOperationException("Falta la planilla de cuentas corrientes.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd());
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Conservar deudas, revisiones y pagos posteriores incluso ante una reversión.
    }
}
