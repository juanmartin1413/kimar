-- Planilla del 17/12/2026. Un vendedor en la lista indica un alta respecto del seed.
LOCK TABLE "Clientes", "Vendedores" IN SHARE ROW EXCLUSIVE MODE;
DO $clientes$
DECLARE
    fila record;
    ids uuid[];
    cliente_id uuid;
    vendedor_id uuid;
    cuit_actual text;
BEGIN
    -- En una instalación vacía el seed aplica esta misma actualización después de crear las carteras.
    IF NOT EXISTS (SELECT FROM "Usuarios") AND NOT EXISTS (SELECT FROM "Clientes") THEN RETURN; END IF;

    FOR fila IN SELECT * FROM (VALUES
            ('Fabric - Olazábal', false, NULL, NULL),
            ('Fabric - Beiro', false, NULL, NULL),
            ('Fabric - Cachimayo', false, NULL, NULL),
            ('Fabric - Vallese', false, NULL, NULL),
            ('Fabric - Doblas', false, NULL, NULL),
            ('Fabric - Artigas', false, NULL, NULL),
            ('Fabric - Honorio', false, NULL, NULL),
            ('Fabric - Asunción', false, NULL, NULL),
            ('Fabric - Directorio', false, NULL, NULL),
            ('Fabric - Falcon', false, NULL, NULL),
            ('Parrilla Sanabria', false, NULL, NULL),
            ('El Pibe Dorrego', true, NULL, NULL),
            ('Fabric - Peñaloza', true, NULL, NULL),
            ('Fabric - Leloir', true, NULL, NULL),
            ('Fabric - Castelar', true, NULL, NULL),
            ('Sushi Club - Maswitch', true, NULL, NULL),
            ('Sushi Club - Nordelta', true, NULL, NULL),
            ('Sushi Club - Lanús', true, NULL, NULL),
            ('Sushi Club - Lomas', true, NULL, NULL),
            ('Eduardo Gazzo', false, NULL, NULL),
            ('Iñaki Restaurante', true, NULL, NULL),
            ('Pescadería Liniers', false, NULL, NULL),
            ('Pescadería Sorrento', false, NULL, NULL),
            ('Pescadería La Esperanza', false, NULL, NULL),
            ('Olivos Gourmet', true, NULL, NULL),
            ('Martín Bouquet', false, NULL, NULL),
            ('The Fish Company', false, NULL, NULL),
            ('Daimus', true, NULL, NULL),
            ('La Segunda', true, NULL, NULL),
            ('La Toscana', false, NULL, NULL),
            ('El Imparcial', true, NULL, NULL),
            ('El Globo', true, NULL, NULL),
            ('Florencia China', false, NULL, NULL),
            ('Ultramarinos', true, NULL, NULL),
            ('Barbacoa', false, NULL, NULL),
            ('Moncada', false, NULL, NULL),
            ('Claudio - Monte Grande', false, NULL, NULL),
            ('Sushi Boom', false, NULL, NULL),
            ('Augusta', true, NULL, NULL),
            ('Lucas Moya', false, NULL, NULL),
            ('Ángel Tornadore', false, NULL, NULL),
            ('Teresa - Mercado Central', false, NULL, NULL),
            ('Gabriel Teresa', false, NULL, NULL),
            ('Ercopez', false, NULL, NULL),
            ('Luis Figuemar', false, NULL, NULL),
            ('Sta. Barbara - Devoto - Natalia', false, NULL, NULL),
            ('Sta. Barbara - Olivos - Salvador', false, NULL, NULL),
            ('Sta. Barbara - Colegiales - Diego', false, NULL, NULL),
            ('Sta. Barbara - Munro - Quique', true, NULL, NULL),
            ('PESCADERIA LUIGI', false, 'Luciano', NULL),
            ('Chuchu', false, NULL, NULL),
            ('Chino Wu', false, NULL, NULL),
            ('Bodegón Maswitch', false, NULL, NULL),
            ('La Pescería', false, NULL, NULL),
            ('Hormiga Negra - Olivos', false, NULL, NULL),
            ('Hormiga Negra - Villa Urquiza', false, NULL, NULL),
            ('Hormiga Negra - San Fernando', false, NULL, NULL),
            ('Hormiga Negra - Almagro', true, NULL, '30717969193'),
            ('Hormiga Negra - Caseros', false, NULL, NULL),
            ('Hormiga Negra - Caballito', true, NULL, '30716079976'),
            ('Hormiga Negra - San Miguel', true, NULL, '30716079976'),
            ('El Viejo Cañón', true, NULL, NULL),
            ('Ana Bolena', true, NULL, NULL),
            ('PESCADORITA', true, 'Manolo', '30711442827'),
            ('DESCAMISADO', false, 'Manolo', NULL),
            ('OSAKI', false, 'Manolo', NULL),
            ('FOODIE', false, 'Manolo', NULL),
            ('BODEGON DEL SUD', false, 'Manolo', NULL),
            ('AKARI', false, 'Manolo', NULL),
            ('LO DE NEGRI', false, 'Manolo', NULL),
            ('LO DE JORGE', false, 'Manolo', NULL),
            ('NEGRITA RESTO', false, 'Manolo', NULL),
            ('GOGO', true, 'Marcos', NULL),
            ('Lo de Carlitos - San Telmo', true, NULL, NULL)
    ) AS planilla(nombre, factura, vendedor_alta, cuit) LOOP
        -- Varias sucursales comparten CUIT. La identidad se resuelve por el nombre completo.
        SELECT array_agg("Id") INTO ids FROM "Clientes"
        WHERE translate(lower(regexp_replace(trim("Nombre"), '[[:space:]]+', ' ', 'g')), 'áéíóúü', 'aeiouu') = translate(lower(regexp_replace(trim(fila.nombre), '[[:space:]]+', ' ', 'g')), 'áéíóúü', 'aeiouu')
           OR (fila.nombre = 'Sushi Club - Maswitch'
               AND lower(trim("Nombre")) = 'sushiclub - maswichtz'
               AND regexp_replace("Cuit", '[^0-9]', '', 'g') = '30719137187');
        IF cardinality(ids) > 1 THEN
            RAISE EXCEPTION 'Coincidencia ambigua para %. Revisar las fichas.', fila.nombre;
        END IF;
        cliente_id := ids[1];
        IF cliente_id IS NULL AND fila.vendedor_alta IS NULL THEN
            RAISE EXCEPTION 'Falta la ficha previa de %. Revisar si fue renombrada.', fila.nombre;
        END IF;
        vendedor_id := NULL;
        IF fila.vendedor_alta IS NOT NULL THEN
            SELECT array_agg("Id") INTO ids FROM "Vendedores"
            WHERE lower(trim("Nombre")) = lower(fila.vendedor_alta) AND "Activo";
            IF coalesce(cardinality(ids), 0) <> 1 THEN
                RAISE EXCEPTION 'No se pudo identificar al vendedor % para %.', fila.vendedor_alta, fila.nombre;
            END IF;
            vendedor_id := ids[1];
        END IF;
        IF cliente_id IS NULL THEN
            IF fila.cuit IS NOT NULL AND EXISTS (SELECT FROM "Clientes"
                WHERE regexp_replace("Cuit", '[^0-9]', '', 'g') = fila.cuit) THEN
                RAISE EXCEPTION 'El CUIT del alta % ya existe con otro nombre. Revisar antes de crear.', fila.nombre;
            END IF;
            INSERT INTO "Clientes" ("Id", "Nombre", "VendedorId", "Activo", "FechaCreacion", "DiasPlazoPago", "RequiereFactura")
            VALUES (gen_random_uuid(), fila.nombre, vendedor_id, true, now(), 15, fila.factura)
            RETURNING "Id" INTO cliente_id;
        END IF;

        SELECT nullif(trim("Cuit"), '') INTO cuit_actual FROM "Clientes" WHERE "Id" = cliente_id;
        IF fila.cuit IS NOT NULL AND cuit_actual IS NOT NULL
           AND regexp_replace(cuit_actual, '[^0-9]', '', 'g') <> fila.cuit THEN
            RAISE EXCEPTION 'El CUIT cargado para % difiere del PDF. Revisar antes de actualizar.', fila.nombre;
        END IF;
        UPDATE "Clientes" SET "RequiereFactura" = fila.factura
        WHERE "Id" = cliente_id AND "RequiereFactura" IS DISTINCT FROM fila.factura;
        IF fila.cuit IS NOT NULL AND cuit_actual IS NULL THEN
            UPDATE "Clientes" SET "Cuit" = fila.cuit WHERE "Id" = cliente_id;
        END IF;
        IF vendedor_id IS NOT NULL THEN
            IF EXISTS (SELECT FROM "Clientes" WHERE "Id" = cliente_id
                       AND "VendedorId" IS NOT NULL AND "VendedorId" <> vendedor_id) THEN
                RAISE EXCEPTION 'El vendedor de la ficha existente % difiere del PDF. Revisar su asignación.', fila.nombre;
            END IF;
            UPDATE "Clientes" SET "VendedorId" = vendedor_id WHERE "Id" = cliente_id AND "VendedorId" IS NULL;
        END IF;
        IF fila.nombre IN ('PESCADORITA', 'NEGRITA RESTO') THEN
            UPDATE "Clientes" SET "Provincia" = 'Buenos Aires'
            WHERE "Id" = cliente_id AND nullif(trim("Provincia"), '') IS NULL;
        END IF;
        IF fila.nombre = 'PESCADORITA' THEN
            UPDATE "Clientes" SET "Calle" = 'Piedras', "Altura" = '1698'
            WHERE "Id" = cliente_id AND nullif(trim("Calle"), '') IS NULL AND nullif(trim("Altura"), '') IS NULL;
            UPDATE "Clientes" SET "Localidad" = 'Caballito, Caba.'
            WHERE "Id" = cliente_id AND nullif(trim("Localidad"), '') IS NULL;
        END IF;
    END LOOP;
    UPDATE "Clientes" SET "RazonSocial" = "Nombre"
    WHERE "RazonSocial" IS NULL OR "RazonSocial" ~ '^[[:space:]]*$';
END $clientes$;
