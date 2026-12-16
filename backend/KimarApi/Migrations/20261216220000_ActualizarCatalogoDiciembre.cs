using KimarApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace KimarApi.Migrations;

[DbContext(typeof(KimarDbContext))]
[Migration("20261216220000_ActualizarCatalogoDiciembre")]
public class ActualizarCatalogoDiciembre : Migration
{
    // El seed inicial usa la misma lista después de crear los usuarios.
    internal const string Aplicar = """
        LOCK TABLE "Productos", "Calidades", "RenglonesFiscalesLibres" IN SHARE ROW EXCLUSIVE MODE;
        DO $catalogo$
        DECLARE
            fila record;
            producto_id uuid;
            candidatos uuid[];
            unidad_actual text;
            siguiente_orden integer;
        BEGIN
            IF NOT EXISTS (SELECT FROM "Productos") AND NOT EXISTS (SELECT FROM "Usuarios") THEN
                RETURN;
            END IF;
            SELECT coalesce(max("Orden"), -1) + 1 INTO siguiente_orden FROM "Productos";

            -- Comprobar las dos bajas y el único cambio de unidad antes de tocar el catálogo.
            FOR fila IN SELECT "Id", "Nombre" FROM "Productos"
                WHERE lower(trim("Nombre")) IN ('filet de merluza negra', 'filet pesca blanca del día')
                   OR (lower(trim("Nombre")) IN ('salmón ahumado', 'salmon ahumado en sobres (250 gr c/u)')
                       AND "Unidad" <> 'unidad')
                FOR UPDATE
            LOOP
                IF EXISTS (SELECT FROM "ItemsVenta" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "ItemsPedido" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "ItemsCompra" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "StockPorProducto" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "StockRealRegistrado" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "MovimientosStock" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "ProductosProveedores" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "Calidades" WHERE "ProductoId" = fila."Id")
                   OR EXISTS (SELECT FROM "RenglonesFiscalesLibres" WHERE "ProductoId" = fila."Id") THEN
                    RAISE EXCEPTION 'La ficha % tiene vínculos. Revisar antes de cambiar la unidad o darla de baja.', fila."Nombre";
                END IF;
            END LOOP;

            FOR fila IN SELECT * FROM (VALUES
                ('Anillas de Calamar', NULL, 'calamares', 'kg', 17500, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Anillas de Calamar partidas', NULL, 'calamares', 'kg', 10800, NULL),
                ('Tubo de Calamar - IQF - KIMAR', 'Tubo de Calamar - IQF - Moraira', 'calamares', 'kg', 16500, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Tubo de Calamar S - Origen Iberconsa', NULL, 'calamares', 'kg', 18000, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Tubo de Calamar M - Origen Iberconsa', 'Tubo de Calamar - Origen Iberconsa', 'calamares', 'kg', 19000, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Tubo de Calamar L - Origen Iberconsa', NULL, 'calamares', 'kg', 20000, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Calamar Entero', NULL, 'calamares', 'kg', 12000, NULL),
                ('Tentáculo de Calamar', NULL, 'calamares', 'kg', 15000, NULL),
                ('Aleta de Calamar', NULL, 'calamares', 'kg', 9000, NULL),
                ('Langostino Pelado con vena', 'Langostino Pelado con vena - Lanzal', 'langostinos', 'kg', 17500, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Langostino Pelado sin vena', 'Langostino Pelado sin vena - Lanzal', 'langostinos', 'kg', 19500, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Langostino Pelado sin vena/partido', 'Langostino Pelado sin vena/partido - Lanzal', 'langostinos', 'kg', 15000, 'Seco|De 4 a 5|De 3.5 a 5'),
                ('Langostino Cola N°0', 'Langostino Cola N°0 - Lanzal', 'langostinos', 'kg', 15500, 'Seco|De 2 a 2.5'),
                ('Langostino Cola N°1', 'Langostino Cola N°1 - Lanzal', 'langostinos', 'kg', 14500, 'Seco|De 2 a 2.5'),
                ('Langostino Cola N°2', 'Langostino Cola N°2 - Lanzal', 'langostinos', 'kg', 13500, 'Seco|De 2 a 2.5'),
                ('Langostino Cola - IQF', 'Langostino Cola - IQF - Lanzal', 'langostinos', 'kg', 14000, 'Seco|De 2 a 2.5'),
                ('Langostino Cola Bloque N°1', NULL, 'langostinos', 'kg', 13500, NULL),
                ('Langostino Cola Rota', NULL, 'langostinos', 'kg', 13000, NULL),
                ('Langostino Entero N°1', 'Langostino Entero N°1 - Lanzal', 'langostinos', 'kg', 15500, 'Seco|De 2 a 2.5'),
                ('Langostino Entero N°2', 'Langostino Entero N°2 - Lanzal', 'langostinos', 'kg', 13000, 'Seco|De 2 a 2.5'),
                ('Kanikama - Sta. Elena industrial', NULL, 'otros', 'kg', 19500, NULL),
                ('Mejillón Pelado 100/200', NULL, 'bivalvos', 'kg', 14500, 'Seco|De 4 a 5'),
                ('Mejillón Media Valva', NULL, 'bivalvos', 'kg', 15500, 'Seco|De 4 a 5'),
                ('Callos de Vieira', NULL, 'bivalvos', 'kg', 45000, 'Seco|De 4 a 5'),
                ('Vieira Media Valva con Coral', NULL, 'bivalvos', 'kg', 54000, NULL),
                ('Ostiones ½ valva', NULL, 'bivalvos', 'kg', 49000, NULL),
                ('Cornalitos', NULL, 'pescados', 'kg', 12500, 'Seco|De 4 a 5'),
                ('Atún Rojo', NULL, 'pescados', 'kg', 36500, NULL),
                ('Pulpo Español T1', NULL, 'pulpos', 'kg', 0, NULL),
                ('Pulpo Español T2', NULL, 'pulpos', 'kg', 0, NULL),
                ('Centolla Mix', NULL, 'pescados', 'kg', 0, NULL),
                ('Filet de Merluza', NULL, 'pescados', 'kg', 0, NULL),
                ('Filet de Abadejo', NULL, 'pescados', 'kg', 0, NULL),
                ('Filet de Lenguado', NULL, 'pescados', 'kg', 0, NULL),
                ('Filet de Salmón Rosado', 'Filet de Salmón', 'pescados', 'kg', 0, NULL),
                ('Salmón Rosado entero', NULL, 'pescados', 'kg', 0, NULL),
                ('Salmon ahumado en sobres (250 gr c/u)', 'Salmón Ahumado', 'pescados', 'unidad', 0, NULL),
                ('Filet de Trucha', NULL, 'pescados', 'kg', 0, NULL),
                ('Trucha Entera', NULL, 'otros', 'kg', 0, NULL)
            ) AS lista(nombre, anterior, categoria, unidad, precio, glaseados) LOOP
                SELECT array_agg("Id") INTO candidatos FROM "Productos"
                WHERE lower(trim("Nombre")) IN (lower(fila.nombre), lower(fila.anterior));
                IF cardinality(candidatos) > 1 THEN
                    RAISE EXCEPTION 'Hay varias fichas para %. Revisar antes de actualizar.', fila.nombre;
                END IF;
                producto_id := candidatos[1];
                IF producto_id IS NULL THEN
                    INSERT INTO "Productos" ("Id", "Nombre", "Categoria", "Unidad", "PrecioKg", "Activo", "Orden")
                    VALUES (gen_random_uuid(), fila.nombre, fila.categoria, fila.unidad, fila.precio, true, siguiente_orden)
                    RETURNING "Id" INTO producto_id;
                    siguiente_orden := siguiente_orden + 1;
                ELSE
                    SELECT "Unidad" INTO unidad_actual FROM "Productos" WHERE "Id" = producto_id;
                    IF unidad_actual <> fila.unidad AND NOT (fila.unidad = 'unidad' AND unidad_actual = 'kg'
                        AND fila.nombre = 'Salmon ahumado en sobres (250 gr c/u)') THEN
                        RAISE EXCEPTION 'Unidad inesperada para %: %. Revisar el stock antes de actualizar.', fila.nombre, unidad_actual;
                    END IF;
                    UPDATE "Productos"
                    SET "Nombre" = fila.nombre, "Categoria" = fila.categoria, "Unidad" = fila.unidad, "PrecioKg" = fila.precio
                    WHERE "Id" = producto_id;
                END IF;

                INSERT INTO "Calidades" ("Id", "ProductoId", "Nombre", "Activo")
                SELECT gen_random_uuid(), producto_id, calidad, true
                FROM unnest(string_to_array(fila.glaseados, '|')) AS variantes(calidad)
                WHERE NOT EXISTS (SELECT FROM "Calidades" c WHERE c."ProductoId" = producto_id
                                  AND lower(trim(c."Nombre")) = lower(calidad));
            END LOOP;

            DELETE FROM "Productos" WHERE lower(trim("Nombre")) IN ('filet de merluza negra', 'filet pesca blanca del día');
        END $catalogo$;
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Aplicar);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Los precios pueden haber sido editados y las fichas nuevas pueden tener movimientos.
    }
}
