using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261212120000_ManuelEncargado")]
public class ManuelEncargado : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        UPDATE "Usuarios" SET "Rol" = 'encargado'
        WHERE lower("Email") = 'manuel.gonzalez@kimarcompany.com.ar';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        UPDATE "Usuarios" SET "Rol" = 'vendedor'
        WHERE lower("Email") = 'manuel.gonzalez@kimarcompany.com.ar' AND "Rol" = 'encargado';
        """);
}
