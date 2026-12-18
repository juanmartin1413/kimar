using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261217120000_ActualizarClientesDiciembre")]
public class ActualizarClientesDiciembre : Migration
{
    internal static string LeerActualizacion()
    {
        using var stream = typeof(ActualizarClientesDiciembre).Assembly.GetManifestResourceStream(
            "KimarApi.Data.Seed.clientes-2026-12-17.sql")
            ?? throw new InvalidOperationException("Falta la actualización de clientes de diciembre.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(LeerActualizacion());

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Las fichas pueden tener ventas, documentos y cambios posteriores.
    }
}
