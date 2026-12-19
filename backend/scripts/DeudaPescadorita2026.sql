-- KIMAR · PESCADORITA · PostgreSQL con la migración DeudasYGrupos aplicada.
-- Ejecutar el archivo completo en una sesión sin transacciones abiertas.
-- 1. Dejar aplicar en false para revisar las 24 filas. No modifica datos de KIMAR.
-- 2. Verificar año, vencimientos y saldos sin pagos previos.
-- 3. Para registrar, completar email_responsable con el correo del operador de KIMAR
--    (admin o gestor), cambiar aplicar a true y ejecutar nuevamente el archivo completo.
-- Una coincidencia dudosa bloquea todo el lote. Las filas ya importadas se omiten.
-- Ante un error, ejecutar ROLLBACK si el editor deja la transacción abierta.

BEGIN;
SET LOCAL lock_timeout = '5s';

CREATE TEMP TABLE pescadorita_2026 (
    fecha date NOT NULL,
    productos text NOT NULL,
    importe numeric(18,2) NOT NULL CHECK (importe > 0),
    factura text PRIMARY KEY,
    vence date,
    resultado text NOT NULL DEFAULT 'Pendiente de importar'
) ON COMMIT DROP;

INSERT INTO pescadorita_2026 (fecha, productos, importe, factura) VALUES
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
    ('2026-12-14', '15 L1', 254100, '2265');

DO $carga$
DECLARE
    aplicar constant boolean := false;
    email_responsable constant text := '';
    cliente uuid;
    plazo integer;
    operador uuid;
    fila record;
    operacion uuid;
    deuda uuid;
    detalle text;
    conflictos text;
BEGIN
    IF (SELECT count(*) FROM pescadorita_2026) <> 24
        OR (SELECT sum(importe) FROM pescadorita_2026) <> 25331955 THEN
        RAISE EXCEPTION 'La planilla debe tener 24 operaciones por $25.331.955';
    END IF;

    IF aplicar THEN
        SELECT "Id" INTO STRICT operador FROM "Usuarios"
        WHERE lower(trim("Email")) = lower(trim(email_responsable))
          AND trim(email_responsable) <> '' AND "Activo" AND "Rol" IN ('admin','gestor');
        LOCK TABLE "Cobranzas" IN SHARE ROW EXCLUSIVE MODE;
    END IF;

    SELECT "Id", "DiasPlazoPago" INTO STRICT cliente, plazo
    FROM "Clientes"
    WHERE upper(trim("Nombre")) = 'PESCADORITA' AND "Activo"
      AND regexp_replace("Cuit", '[^0-9]', '', 'g') = '30711442827';
    IF plazo IS NULL OR plazo NOT BETWEEN 0 AND 3650 THEN
        RAISE EXCEPTION 'Revisar plazo de pago de PESCADORITA';
    END IF;
    UPDATE pescadorita_2026 SET vence = fecha + plazo;

    FOR fila IN SELECT * FROM pescadorita_2026 ORDER BY fecha LOOP
        -- Identificador estable por factura. La revisión original sobrevive a correcciones y pagos.
        operacion := ('d6540fef-7462-4be9-a256-20260000' || fila.factura)::uuid;
        IF EXISTS (
            SELECT 1 FROM "RevisionesDeuda" r JOIN "Cobranzas" c ON c."Id" = r."CobranzaId"
            WHERE r."Id" = operacion AND c."ClienteId" = cliente
              AND r."Datos"::jsonb ->> 'factura' = fila.factura
              AND (r."Datos"::jsonb ->> 'fechaOperacion')::date = fila.fecha
              AND (r."Datos"::jsonb ->> 'total')::numeric = fila.importe
              AND r."Datos"::jsonb ->> 'observaciones' = fila.productos
        ) THEN
            UPDATE pescadorita_2026 SET resultado = 'Ya importada' WHERE factura = fila.factura;
        ELSIF EXISTS (SELECT 1 FROM "RevisionesDeuda" WHERE "Id" = operacion)
           OR EXISTS (
              SELECT 1 FROM "Cobranzas" c LEFT JOIN "Ventas" v ON v."Id" = c."VentaId"
              WHERE c."ClienteId" = cliente AND (
                  ltrim(trim(c."FacturaExterna"), '0') = fila.factura OR
                  (coalesce(c."FechaOperacion", v."FechaEntrega") = fila.fecha AND c."Monto" = fila.importe)
              )
           ) OR EXISTS (
              SELECT 1 FROM "ComprobantesFiscales" f
              WHERE f."Origen" = 'libre' AND f."Tipo" = 1 AND f."Estado" = 'autorizado'
                AND f."Ambiente" = 'production' AND f."Fecha" = fila.fecha AND f."Total" = fila.importe
                AND (f."ClienteId" = cliente OR f."ReceptorCuit" = '30711442827')
           ) THEN
            UPDATE pescadorita_2026 SET resultado = 'Revisar posible duplicado' WHERE factura = fila.factura;
        ELSIF aplicar THEN
            deuda := gen_random_uuid();
            detalle := jsonb_build_object(
                'operacionId', operacion, 'clienteId', cliente, 'fechaOperacion', fila.fecha,
                'vencimiento', fila.vence, 'total', fila.importe, 'factura', fila.factura,
                'items', '[]'::jsonb, 'historicos', '[]'::jsonb, 'observaciones', fila.productos
            )::text;
            INSERT INTO "Cobranzas"
                ("Id","ClienteId","FechaOperacion","Fecha","Monto","FormaPago","Estado","FechaCreacion",
                 "Observaciones","FacturaExterna","DetalleExterno","PagadoHistorico","RevisionId")
            VALUES (deuda,cliente,fila.fecha,fila.vence,fila.importe,'','pendiente',now(),
                    fila.productos,fila.factura,detalle,0,operacion);
            INSERT INTO "RevisionesDeuda" ("Id","CobranzaId","UsuarioId","Registro","Datos")
            VALUES (operacion,deuda,operador,now(),detalle);
            UPDATE pescadorita_2026 SET resultado = 'Importada' WHERE factura = fila.factura;
        END IF;
    END LOOP;

    SELECT string_agg(factura, ', ' ORDER BY fecha) INTO conflictos FROM pescadorita_2026
    WHERE resultado = 'Revisar posible duplicado';
    IF aplicar AND conflictos IS NOT NULL THEN
        RAISE EXCEPTION 'Carga cancelada. Revisar facturas %', conflictos;
    END IF;
EXCEPTION
    WHEN no_data_found OR too_many_rows THEN
        RAISE EXCEPTION 'Verificar cliente activo PESCADORITA, CUIT 30711442827 y, al aplicar, email de un único admin o gestor activo';
END $carga$;

SELECT fecha, vence, productos AS observaciones, factura AS factura_externa, importe, resultado,
       sum(importe) OVER () AS total_planilla,
       coalesce(sum(importe) FILTER (WHERE resultado = 'Importada') OVER (), 0) AS agregado_esta_vez
FROM pescadorita_2026 ORDER BY fecha;
COMMIT;
