BEGIN;
SET LOCAL lock_timeout='4s';
SET LOCAL statement_timeout='20s';
LOCK TABLE "Proveedores" IN SHARE MODE;
LOCK TABLE "CompromisosProveedor","CuotasProveedor" IN SHARE ROW EXCLUSIVE MODE;

CREATE TEMP TABLE filas_prov (
  fila int PRIMARY KEY, proveedor text NOT NULL, fecha date NOT NULL,
  monto numeric(18,2) NOT NULL CHECK(monto>0), concepto text NOT NULL,
  medio text NOT NULL CHECK(medio IN ('efectivo','transferencia','echeq')),
  UNIQUE(proveedor,fecha,monto)
) ON COMMIT DROP;

INSERT INTO filas_prov
SELECT * FROM json_to_recordset(convert_from(decode('__LOTE__','base64'),'UTF8')::json)
AS f(fila int, proveedor text, fecha date, monto numeric, concepto text, medio text);

CREATE TEMP TABLE lote_prov ON COMMIT DROP AS
SELECT f.*, p."Id" proveedor_id,
       ('defc63a2-01f1-4e0d-b709-20261223' || lpad(f.fila::text,4,'0'))::uuid compromiso_id,
       ('f75883d4-9e21-4b14-83db-20261223' || lpad(f.fila::text,4,'0'))::uuid cuota_id
FROM filas_prov f
JOIN "Proveedores" p ON p."Nombre" = f.proveedor AND p."Activo";

DO $validar$
DECLARE conflicto record;
BEGIN
  IF EXISTS (SELECT 1 FROM filas_prov f LEFT JOIN lote_prov l USING(fila)
             GROUP BY f.fila HAVING count(l.proveedor_id) <> 1) THEN
    RAISE EXCEPTION 'Falta un proveedor activo o su nombre es ambiguo. Verificar el listado.';
  END IF;
  IF (SELECT count(*) FROM lote_prov) <> 13 OR (SELECT sum(monto) FROM lote_prov) <> __TOTAL__ THEN
    RAISE EXCEPTION 'El lote debe contener 13 filas por __TOTAL__.';
  END IF;
  SELECT l.* INTO conflicto FROM lote_prov l
  JOIN "CompromisosProveedor" c ON c."ProveedorId"=l.proveedor_id
  JOIN "CuotasProveedor" q ON q."CompromisoId"=c."Id"
  WHERE q."Fecha"=l.fecha AND q."Monto"=l.monto AND q."Id"<>l.cuota_id LIMIT 1;
  IF FOUND THEN
    RAISE EXCEPTION 'Posible duplicado en fila % de %, vencimiento %, monto %. Revisar antes de cargar.',
      conflicto.fila, conflicto.proveedor, conflicto.fecha, conflicto.monto;
  END IF;
  SELECT l.* INTO conflicto FROM lote_prov l
  LEFT JOIN "CompromisosProveedor" c ON c."Id"=l.compromiso_id
  LEFT JOIN "CuotasProveedor" q ON q."Id"=l.cuota_id
  WHERE (c."Id" IS NOT NULL OR q."Id" IS NOT NULL) AND
    (c."ProveedorId" IS DISTINCT FROM l.proveedor_id OR c."CompraId" IS NOT NULL
     OR c."Concepto" IS DISTINCT FROM l.concepto OR q."CompromisoId" IS DISTINCT FROM l.compromiso_id
     OR q."Fecha" IS DISTINCT FROM l.fecha OR q."Monto" IS DISTINCT FROM l.monto
     OR q."FormaPago" IS DISTINCT FROM l.medio) LIMIT 1;
  IF FOUND THEN
    RAISE EXCEPTION 'La fila % ya existe con datos diferentes. No se sobrescribe.', conflicto.fila;
  END IF;
END $validar$;

SELECT l.fila, l.proveedor, to_char(l.fecha,'DD/MM/YYYY') vencimiento, l.monto, l.medio, l.concepto,
       coalesce('Existente - ' || q."Estado",'Nueva - pendiente') resultado
FROM lote_prov l LEFT JOIN "CuotasProveedor" q ON q."Id"=l.cuota_id ORDER BY l.fecha,l.fila;

INSERT INTO "CompromisosProveedor" ("Id","ProveedorId","CompraId","Concepto","Observaciones","FechaCreacion")
SELECT compromiso_id, proveedor_id, NULL, concepto, 'Listado 23/12/2026 - fila ' || fila, now()
FROM lote_prov l WHERE NOT EXISTS (SELECT 1 FROM "CompromisosProveedor" WHERE "Id"=l.compromiso_id);

INSERT INTO "CuotasProveedor" ("Id","CompromisoId","Fecha","Monto","FormaPago","Estado")
SELECT cuota_id, compromiso_id, fecha, monto, medio, 'pendiente'
FROM lote_prov l WHERE NOT EXISTS (SELECT 1 FROM "CuotasProveedor" WHERE "Id"=l.cuota_id);

SELECT coalesce(l.proveedor,'TOTAL') proveedor, count(*) cuotas, sum(q."Monto") importe_lote,
       coalesce(sum(q."Monto") FILTER (WHERE q."Estado"='pendiente'),0) pendiente
FROM lote_prov l JOIN "CuotasProveedor" q ON q."Id"=l.cuota_id
GROUP BY ROLLUP(l.proveedor) ORDER BY grouping(l.proveedor), l.proveedor;
ROLLBACK;
