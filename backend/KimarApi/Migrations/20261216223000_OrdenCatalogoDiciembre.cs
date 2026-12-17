using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261216223000_OrdenCatalogoDiciembre")]
public class OrdenCatalogoDiciembre : Migration
{
    internal const string Aplicar = """
        LOCK TABLE "Productos" IN SHARE ROW EXCLUSIVE MODE;
        WITH catalogo AS (
            SELECT * FROM unnest(ARRAY[
                'Anillas de Calamar',
                'Anillas de Calamar partidas',
                'Tubo de Calamar - IQF - KIMAR',
                'Tubo de Calamar S - Origen Iberconsa',
                'Tubo de Calamar M - Origen Iberconsa',
                'Tubo de Calamar L - Origen Iberconsa',
                'Calamar Entero',
                'Tentáculo de Calamar',
                'Aleta de Calamar',
                'Langostino Pelado con vena',
                'Langostino Pelado sin vena',
                'Langostino Pelado sin vena/partido',
                'Langostino Cola N°0',
                'Langostino Cola N°1',
                'Langostino Cola N°2',
                'Langostino Cola - IQF',
                'Langostino Cola Bloque N°1',
                'Langostino Cola Rota',
                'Langostino Entero N°1',
                'Langostino Entero N°2',
                'Kanikama - Sta. Elena industrial',
                'Mejillón Pelado 100/200',
                'Mejillón Media Valva',
                'Callos de Vieira',
                'Vieira Media Valva con Coral',
                'Ostiones ½ valva',
                'Cornalitos',
                'Atún Rojo',
                'Pulpo Español T1',
                'Pulpo Español T2',
                'Centolla Mix',
                'Filet de Merluza',
                'Filet de Abadejo',
                'Filet de Lenguado',
                'Filet de Salmón Rosado',
                'Salmón Rosado entero',
                'Salmon ahumado en sobres (250 gr c/u)',
                'Filet de Trucha',
                'Trucha Entera'
            ]) WITH ORDINALITY AS lista(nombre, posicion)
        ), posiciones AS (
            SELECT p."Id", (row_number() OVER (
                ORDER BY c.posicion NULLS LAST, p."Orden", p."Nombre", p."Id"
            ) - 1)::integer AS orden
            FROM "Productos" p
            LEFT JOIN catalogo c ON lower(trim(p."Nombre")) = lower(c.nombre)
        )
        UPDATE "Productos" p SET "Orden" = posiciones.orden
        FROM posiciones WHERE p."Id" = posiciones."Id" AND p."Orden" <> posiciones.orden;
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Aplicar);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // El orden manual anterior es específico de cada instalación.
    }
}
