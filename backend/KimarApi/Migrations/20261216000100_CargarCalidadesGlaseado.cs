using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261216000100_CargarCalidadesGlaseado")]
public class CargarCalidadesGlaseado : Migration
{
    // También se aplica después de cargar los productos en una instalación nueva.
    internal const string InsertarFaltantes = """
        WITH catalogo(producto, calidades) AS (
            VALUES
                ('Anillas de Calamar', ARRAY['Seco', 'De 4 a 5', 'De 3.5 a 5']),
                ('Tubo de Calamar - IQF - Moraira', ARRAY['Seco', 'De 4 a 5', 'De 3.5 a 5']),
                ('Tubo de Calamar - Origen Iberconsa', ARRAY['Seco', 'De 4 a 5', 'De 3.5 a 5']),
                ('Langostino Pelado con vena - Lanzal', ARRAY['Seco', 'De 4 a 5', 'De 3.5 a 5']),
                ('Langostino Pelado sin vena - Lanzal', ARRAY['Seco', 'De 4 a 5', 'De 3.5 a 5']),
                ('Langostino Pelado sin vena/partido - Lanzal', ARRAY['Seco', 'De 4 a 5', 'De 3.5 a 5']),
                ('Langostino Cola N°0 - Lanzal', ARRAY['Seco', 'De 2 a 2.5']),
                ('Langostino Cola N°1 - Lanzal', ARRAY['Seco', 'De 2 a 2.5']),
                ('Langostino Cola N°2 - Lanzal', ARRAY['Seco', 'De 2 a 2.5']),
                ('Langostino Cola - IQF - Lanzal', ARRAY['Seco', 'De 2 a 2.5']),
                ('Langostino Entero N°1 - Lanzal', ARRAY['Seco', 'De 2 a 2.5']),
                ('Langostino Entero N°2 - Lanzal', ARRAY['Seco', 'De 2 a 2.5']),
                ('Mejillón Pelado 100/200', ARRAY['Seco', 'De 4 a 5']),
                ('Mejillón Media Valva', ARRAY['Seco', 'De 4 a 5']),
                ('Callos de Vieira', ARRAY['Seco', 'De 4 a 5']),
                ('Cornalitos', ARRAY['Seco', 'De 4 a 5'])
        )
        INSERT INTO "Calidades" ("Id", "ProductoId", "Nombre", "Activo")
        SELECT gen_random_uuid(), p."Id", calidad, true
        FROM catalogo
        JOIN "Productos" p ON lower(trim(p."Nombre")) = lower(producto)
        CROSS JOIN LATERAL unnest(calidades) AS variante(calidad)
        WHERE NOT EXISTS (
            SELECT 1 FROM "Calidades" c
            WHERE c."ProductoId" = p."Id" AND lower(trim(c."Nombre")) = lower(calidad)
        )
        ON CONFLICT ("ProductoId", "Nombre") DO NOTHING;
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(InsertarFaltantes);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Las variantes pueden estar vinculadas a ventas, compras y movimientos posteriores.
    }
}
