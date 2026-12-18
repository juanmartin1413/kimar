\set ON_ERROR_STOP on
\encoding UTF8
\pset format unaligned
\pset tuples_only on

BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
SELECT json_build_object(
    'exportadoEn', current_timestamp,
    'migracionAplicada', EXISTS (
        SELECT FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261217120000_ActualizarClientesDiciembre'
    ),
    'clientes', (
        SELECT coalesce(json_agg(c ORDER BY c."Nombre", c."Id"), '[]'::json)
        FROM (
            SELECT "Id", "Nombre", "Activo", "VendedorId", "RequiereFactura", "Cuit", "RazonSocial",
                   "Calle", "Altura", "Localidad", "Provincia"
            FROM public."Clientes"
        ) c
    ),
    'vendedores', (
        SELECT coalesce(json_agg(v ORDER BY v."Nombre", v."Id"), '[]'::json)
        FROM (SELECT "Id", "Nombre", "Activo" FROM public."Vendedores") v
    )
)
\g clientes-kimar-revision.json
COMMIT;
