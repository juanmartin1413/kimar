-- Planillas de apertura. EF ejecuta todo en la transacción de la migración.
-- No se crean clientes ni se modifican operaciones anteriores.
DO $deudas$
DECLARE
    fila record;
    ids uuid[];
    cliente uuid;
    plazo integer;
    cuit text;
    operacion uuid;
    deuda uuid;
    detalle text;
    cargadas integer := 0;
    agregado numeric := 0;
    -- Las revisiones automáticas no se atribuyen a un operador humano.
    sistema constant uuid := '00000000-0000-0000-0000-000000000000';
BEGIN
    -- En una instalación nueva aún no hay cartera. No sembrar deuda real en ella.
    IF NOT EXISTS (SELECT FROM "Clientes") THEN RETURN; END IF;
    LOCK TABLE "Cobranzas" IN SHARE ROW EXCLUSIVE MODE;

    FOR fila IN
        WITH pescadorita(fecha, productos, importe, factura) AS (VALUES
            ('2026-11-14', '30dv - 30L1 - 8 vieira', 1557270, '2146'),
            ('2026-11-16', '15 L1 - 8kg vieira', 767745, '2150'),
            ('2026-11-17', '20dv', 384780, '2156'),
            ('2026-11-19', '10dv - 15L1', 437415, '2166'),
            ('2026-11-20', '20dv - 8 vieira', 907500, '2169'),
            ('2026-11-21', '50dv - 16 vieira - 15 L1 - 15c0', 2504700, '2175'),
            ('2026-11-23', '30 tubo - 15 L1 - 15 C0', 1020030, '2176'),
            ('2026-11-24', '20dv - 15 L1', 629805, '2180'),
            ('2026-11-25', '15 L1 - 8kg vieira', 767745, '2186'),
            ('2026-11-26', '30 dv', 577170, '2189'),
            ('2026-11-27', '20 tubo - 10 ostion vieira', 1001880, '2193'),
            ('2026-11-28', '50dv - 30 L1 - 15 C0', 1704285, '2199'),
            ('2026-11-30', '20 dv - 10 vieira', 1038180, '2202'),
            ('2026-12-01', '40 tubo - 30 L1 - 15 C0', 1528835, '2206'),
            ('2026-12-03', '20 tubo - 20dv - 15L1', 1038180, '2225'),
            ('2026-12-04', '20 dv - 10 ostion', 1062380, '2228'),
            ('2026-12-05', '40 dv - 30L1 - 15C0 - 10 ostion', 2231845, '2232'),
            ('2026-12-07', '20dv - 15 L1', 663080, '2235'),
            ('2026-12-08', '30dv - 10 tubo - 10 ostion', 1454420, '2242'),
            ('2026-12-09', '15 c0 - 15 L1', 506385, '2246'),
            ('2026-12-10', '20dv - 10 vieira', 1062380, '2253'),
            ('2026-12-11', '15C0 - 15 L1', 506385, '2260'),
            ('2026-12-12', '40 dv - 15 L1 - 10 vieira', 1725460, '2263'),
            ('2026-12-14', '15 L1', 254100, '2265')
        ), tubos(clave, nombre, fecha, cantidad, precio) AS (VALUES
            ('0001', 'BODEGON DEL SUD', DATE '2026-12-16', 15, 15500),
            ('0002', 'DESCAMISADO',     DATE '2026-12-12', 20, 16500),
            ('0003', 'NEGRITA RESTO',   DATE '2026-12-11', 15, 15800),
            ('0004', 'NEGRITA RESTO',   DATE '2026-12-18', 15, 15800),
            ('0005', 'FOODIE',          DATE '2026-12-04', 10, 16500),
            ('0006', 'FOODIE',          DATE '2026-12-10', 20, 16500)
        )
        SELECT factura AS clave, 'PESCADORITA' AS nombre, fecha::date AS fecha,
               importe, factura, productos AS observaciones, '[]'::jsonb AS items
        FROM pescadorita
        UNION ALL
        SELECT clave, nombre, fecha, cantidad * precio, NULL, NULL,
               jsonb_build_array(jsonb_build_object('descripcion', 'Tubo de calamar',
                   'unidad', 'kg', 'cantidad', cantidad, 'precio', precio))
        FROM tubos
        ORDER BY fecha, clave
    LOOP
        -- Las claves de Pescadorita coinciden con las del script manual anterior.
        operacion := ('d6540fef-7462-4be9-a256-20260000' || fila.clave)::uuid;
        IF EXISTS (SELECT FROM "RevisionesDeuda" WHERE "Id" = operacion) THEN
            CONTINUE;
        END IF;

        SELECT array_agg("Id") INTO ids FROM "Clientes"
        WHERE translate(lower(regexp_replace(trim("Nombre"), '[[:space:]]+', ' ', 'g')),
                        'áéíóúüÁÉÍÓÚÜ', 'aeiouuaeiouu') = lower(fila.nombre);
        IF cardinality(ids) IS DISTINCT FROM 1 THEN
            RAISE WARNING 'Deuda omitida por ficha ausente o ambigua: % %', fila.nombre, fila.fecha;
            CONTINUE;
        END IF;
        cliente := ids[1];
        SELECT "DiasPlazoPago", regexp_replace("Cuit", '[^0-9]', '', 'g') INTO plazo, cuit
        FROM "Clientes" WHERE "Id" = cliente AND "Activo" FOR SHARE;
        IF plazo IS NULL OR plazo NOT BETWEEN 0 AND 3650
           OR (fila.nombre = 'PESCADORITA' AND cuit IS DISTINCT FROM '30711442827') THEN
            RAISE WARNING 'Deuda omitida por estado, plazo o CUIT: % %', fila.nombre, fila.fecha;
            CONTINUE;
        END IF;

        -- Comparar contra el importe original incluso si la operación ya se cobró.
        -- Una coincidencia afecta sólo a esa fila. No reabrir deudas anuladas.
        IF EXISTS (
            SELECT FROM "Cobranzas" c LEFT JOIN "Ventas" v ON v."Id" = c."VentaId"
            WHERE c."ClienteId" = cliente AND (
                (fila.factura IS NOT NULL AND ltrim(trim(c."FacturaExterna"), '0') = fila.factura)
                OR (coalesce(c."FechaOperacion", v."FechaEntrega") = fila.fecha AND c."Monto" = fila.importe)
            )
        ) OR EXISTS (
            SELECT FROM "Ventas" v WHERE v."ClienteId" = cliente
              AND v."FechaEntrega" = fila.fecha AND v."Total" = fila.importe
        ) OR EXISTS (
            SELECT FROM "ComprobantesFiscales" f
            WHERE f."Origen" = 'libre' AND f."Tipo" = 1 AND f."Estado" = 'autorizado'
              AND f."Ambiente" = 'production' AND f."Fecha" = fila.fecha AND f."Total" = fila.importe
              AND (f."ClienteId" = cliente OR (f."ClienteId" IS NULL AND length(cuit) = 11
                   AND regexp_replace(f."ReceptorCuit", '[^0-9]', '', 'g') = cuit))
        ) THEN
            RAISE WARNING 'Revisar coincidencia omitida: % % importe %', fila.nombre, fila.fecha, fila.importe;
            CONTINUE;
        END IF;

        deuda := gen_random_uuid();
        detalle := jsonb_build_object(
            'operacionId', operacion, 'clienteId', cliente, 'fechaOperacion', fila.fecha,
            'vencimiento', fila.fecha + plazo, 'total', fila.importe, 'factura', fila.factura,
            'items', fila.items, 'historicos', '[]'::jsonb, 'observaciones', fila.observaciones,
            'fuente', '20261219160000_ImportarDeudasDiciembre'
        )::text;
        INSERT INTO "Cobranzas"
            ("Id","ClienteId","FechaOperacion","Fecha","Monto","FormaPago","Estado","FechaCreacion",
             "Observaciones","FacturaExterna","DetalleExterno","PagadoHistorico","RevisionId")
        VALUES (deuda,cliente,fila.fecha,fila.fecha + plazo,fila.importe,'','pendiente',now(),
                fila.observaciones,fila.factura,detalle,0,operacion);
        INSERT INTO "RevisionesDeuda" ("Id","CobranzaId","UsuarioId","Registro","Datos")
        VALUES (operacion,deuda,sistema,now(),detalle);
        cargadas := cargadas + 1;
        agregado := agregado + fila.importe;
    END LOOP;
    RAISE NOTICE 'Planillas diciembre: % de 30 deudas nuevas, importe agregado %', cargadas, agregado;
END $deudas$;
