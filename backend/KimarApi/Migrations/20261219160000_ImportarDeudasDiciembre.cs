using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261219160000_ImportarDeudasDiciembre")]
public class ImportarDeudasDiciembre : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(ImportarDeudasDiciembre).Assembly.GetManifestResourceStream(
            "KimarApi.Data.Seed.deudas-2026-12-19.sql")
            ?? throw new InvalidOperationException("Falta la planilla de deudas de diciembre.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd());
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Conservar deudas, revisiones y pagos posteriores incluso ante una reversión.
    }
}
