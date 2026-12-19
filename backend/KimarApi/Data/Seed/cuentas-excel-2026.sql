-- Cuentas corrientes KIMAR 2026. Solo filas conciliadas. Una fecha de emisión exige factura libre.
-- El archivo completo corre dentro de una sola transacción de migración.
DO $cuentas$
DECLARE
    r record;
    operacion uuid;
    deuda uuid;
    cliente uuid;
    plazo integer;
    fecha date;
    vence date;
    datos text;
    libre uuid;
    externa text;
BEGIN
    IF NOT EXISTS (SELECT FROM "Clientes") THEN RETURN; END IF;
    LOCK TABLE "Cobranzas" IN SHARE ROW EXCLUSIVE MODE;
    FOR r IN SELECT * FROM (VALUES
        (1,2,'GRUPO QUATRO - HONORIO','6f30f93b-d827-4f40-8956-3b846e119500','Fabric - Honorio','2026-12-15','2026-12-22','5008',NULL,207200,'14 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":14,"precio":14800}]',NULL,NULL),
        (2,2,'GRUPO QUATRO - HONORIO DEPOSITO','80f00186-2806-415c-af54-86d498cb4f23','Fabric - Honorio Deposito','2026-12-15','2026-12-22','5009',NULL,680800,'46 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":46,"precio":14800}]',NULL,NULL),
        (3,2,'GRUPO QUATRO - CACHIMAYO','9dbd7f47-ab45-428a-9c78-d3efdf4dfda9','Fabric - Cachimayo','2026-12-08','2026-12-15','2861',NULL,236800,'16 KG COLA CAJITA x  $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":16,"precio":14800}]',NULL,NULL),
        (4,2,'GRUPO QUATRO - DOBLAS','bc9f486a-fdc6-4beb-8745-e712ac483330','Fabric - Doblas','2026-12-15','2026-12-22','5006',NULL,207200,'14 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":14,"precio":14800}]',NULL,NULL),
        (5,2,'GRUPO QUATRO - FABRIC OLAZABAL','0f6e2759-43fb-491c-b224-840176793cd5','Fabric - Olazábal','2026-12-15','2026-12-22','5007',NULL,266400,'18 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":18,"precio":14800}]',NULL,NULL),
        (6,2,'GRUPO QUATRO - FABRIC ASUNCION','61dc5d38-72d0-45c4-8e69-f29649f10989','Fabric - Asunción','2026-12-15','2026-12-22','5010',NULL,670900,'38 KG COLA CAJITA x $14800 / 7 KG TUBO DE CALAMAR x $15500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":38,"precio":14800},{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":7,"precio":15500}]',NULL,NULL),
        (7,2,'GRUPO QUATRO - FABRIC BEIRO','aba64cf9-4b6f-4bd3-a320-a44e160dc48a','Fabric - Beiro','2026-12-15','2026-12-22','5003',NULL,325600,'22 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":22,"precio":14800}]',NULL,NULL),
        (8,2,'GRUPO QUATRO - FABRIC CACHIMAYO','9dbd7f47-ab45-428a-9c78-d3efdf4dfda9','Fabric - Cachimayo','2026-12-15','2026-12-22','5005',NULL,296000,'20 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":20,"precio":14800}]',NULL,NULL),
        (9,2,'GRUPO QUATRO - FABRIC DIRECTORI','8381f1b9-6470-4e15-ab2d-cb00d2ab892a','Fabric - Directorio','2026-12-15','2026-12-22','5004',NULL,236800,'16 KG COLA CAJITA x $14800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":16,"precio":14800}]',NULL,NULL),
        (10,2,'GRUPO QUATRO - FABRIC FALCON','5350c4ef-cebc-438a-b831-6ff443c46c8b','Fabric - Falcon','2026-12-15','2026-12-22','5011',NULL,493300,'26 KG COLA CAJITA x $14800 / 7 KG TUBO DE CALAMAR x $15500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":26,"precio":14800},{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":7,"precio":15500}]',NULL,NULL),
        (11,2,'PIBE','f6ad7084-7294-4743-bbf3-11d78a482ffe','El Pibe Dorrego','2026-12-15','2026-12-22','5001','9',937750,'LANGOSTINO ENTERO 50 KG x $15500','[{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":50,"precio":15500}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (11,3,'PIBE','f6ad7084-7294-4743-bbf3-11d78a482ffe','El Pibe Dorrego','2026-12-16','2026-12-23','5036','14',937750,'LANGOSTINO ENTERO 50 KG x $15500','[{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":50,"precio":15500}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (12,2,'PEÑALOZA','6599617f-24db-45c2-8781-e48dda85452c','Fabric - Peñaloza','2026-12-15','2026-12-22','5002','1',788920,'30 KG COLA CAJITA x $14500 / 14 KG TUBO DE CALAMAR x $15500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":30,"precio":14500},{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":14,"precio":15500}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-15'),
        (17,2,'CLUB MASCHWITZ','034e2a64-eb53-4d38-93ed-52918e0e72bc','SUSHICLUB - MASWICHTZ','2026-12-09','2026-12-23','2873','2251',580800,'COLA CAJITA 30 KG x $16000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":30,"precio":16000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (17,3,'CLUB MASCHWITZ','034e2a64-eb53-4d38-93ed-52918e0e72bc','SUSHICLUB - MASWICHTZ','2026-12-16','2026-12-30','5029','15',1548800,'COLA CAJITA 80 KG x $16000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":80,"precio":16000}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (19,2,'LELOIR','27b91cfb-a11f-4dac-9a97-4a197b337d08','Fabric - Leloir','2026-12-16','2026-12-23','5028','16',428340,'COLA CAJITA 30 KG x $11800','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":30,"precio":11800}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (21,2,'SUSHI CLUB - MAR DE LAS PAMPAS','1359c77b-85b4-40be-9460-b2aac8810f61','SUSHICLUB - MAR DE LAS PAMPAS','2026-12-17','2026-12-24',NULL,'7',1052700,'COLA DE LANGOSTINO 60 KG x $14500','[{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":60,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (22,2,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-11-20','2026-11-27','4976','2171',471900,'COLA CAJITA 30 KG x $13000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":30,"precio":13000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,3,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-11-24','2026-12-01','4986','2178',629200,'COLA CAJITA 40 KG x $13000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":13000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,4,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-11-27','2026-12-04','2835','2195',314600,'COLA CAJITA 20 KG x $13000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":20,"precio":13000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,5,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-11-30','2026-12-07',NULL,'2204',629200,'COLA CAJITA 40 KG x $13000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":13000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,6,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-12-02','2026-12-09','2732','2219',526350,'COLA CAJITA 30 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":30,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,7,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-12-05','2026-12-12','2761','2234',701800,'COLA CAJITA 40 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,8,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-12-09','2026-12-16','2870','2247',701800,'COLA CAJITA 40 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,9,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-12-14','2026-12-21','2800','2268',701800,'COLA CAJITA 40 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (22,10,'CLUB LOMAS','a32d91d8-f8f1-48fa-a0ca-1c29de7aff04','Sushi Club - Lomas','2026-12-16','2026-12-23','5027','10',701800,'COLA CAJITA 40 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (23,2,'CLUB LANUS','9f7d8b56-fa55-4875-9044-6015292c1e13','Sushi Club - Lanús','2026-11-27','2026-12-04','2836','2196',157300,'COLA CAJITA 10 KG x $13000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":10,"precio":13000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (23,3,'CLUB LANUS','9f7d8b56-fa55-4875-9044-6015292c1e13','Sushi Club - Lanús','2026-12-01','2026-12-08','2851','2205',629200,'COLA CAJITA 40 KG x $13000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":13000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (23,4,'CLUB LANUS','9f7d8b56-fa55-4875-9044-6015292c1e13','Sushi Club - Lanús','2026-12-05','2026-12-12','2763','2233',701800,'COLA CAJITA 40 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (23,5,'CLUB LANUS','9f7d8b56-fa55-4875-9044-6015292c1e13','Sushi Club - Lanús','2026-12-11','2026-12-14','2888','2261',526350,'COLA CAJITA 30 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":30,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (23,6,'CLUB LANUS','9f7d8b56-fa55-4875-9044-6015292c1e13','Sushi Club - Lanús','2026-12-14','2026-12-21','2800','2269',701800,'COLA CAJITA 40 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":40,"precio":14500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (24,2,'BOUQUET','1581f094-2e3d-4cc2-a1ab-2e3cc533f49b','Martín Bouquet','2026-12-03',NULL,'2738',NULL,420000,'TUBO DE CALAMAR 24 KG x $17500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":24,"precio":17500}]',NULL,NULL),
        (25,2,'GAZZO','3f37945b-05e9-4899-9500-2d5176812986','Eduardo Gazzo','2026-09-09',NULL,'4556',NULL,2586000,'TUBO DE CALAMAR 96 KG x $16500 / LANGOSTINO DV 24 KG x $18500 / LANGOSTINO DV Part 24 KG x $15500 / COLA DE LANGOSTINO N°1 12 KG x $15500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":96,"precio":16500},{"descripcion":"LANGOSTINO DV","unidad":"kg","cantidad":24,"precio":18500},{"descripcion":"LANGOSTINO DV Part","unidad":"kg","cantidad":24,"precio":15500},{"descripcion":"COLA DE LANGOSTINO N°1","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL),
        (25,6,'GAZZO','3f37945b-05e9-4899-9500-2d5176812986','Eduardo Gazzo','2026-09-30',NULL,'4707',NULL,5676000,'TUBO DE CALAMAR IQF 60 KG x $16500 / LANGOSTINO N.°1 24 KG x $14500 / COLA CAJITA 24 KG x $15500 / LANGOSTINO PELADO DV 24 KG x $18500 / LANGOSTINO PELADO DV Partido 24 KG x $15500 / TUBO DE CALAMAR IBER 175 KG x $18000','[{"descripcion":"TUBO DE CALAMAR IQF","unidad":"kg","cantidad":60,"precio":16500},{"descripcion":"LANGOSTINO N.°1","unidad":"kg","cantidad":24,"precio":14500},{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":24,"precio":15500},{"descripcion":"LANGOSTINO PELADO DV","unidad":"kg","cantidad":24,"precio":18500},{"descripcion":"LANGOSTINO PELADO DV Partido","unidad":"kg","cantidad":24,"precio":15500},{"descripcion":"TUBO DE CALAMAR IBER","unidad":"kg","cantidad":175,"precio":18000}]',NULL,NULL),
        (25,12,'GAZZO','3f37945b-05e9-4899-9500-2d5176812986','Eduardo Gazzo','2026-11-18',NULL,'4965',NULL,3558000,'LANGOSTINO DV Part 36 KG x $14500 / LANGOSTINO PELADO DV 24 KG x $18500 / TUBO DE CALAMAR 144 KG x $18000','[{"descripcion":"LANGOSTINO DV Part","unidad":"kg","cantidad":36,"precio":14500},{"descripcion":"LANGOSTINO PELADO DV","unidad":"kg","cantidad":24,"precio":18500},{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":144,"precio":18000}]',NULL,NULL),
        (26,4,'SORRENTO','9b4cc0ff-d111-4fd5-acba-cf2864f3e650','Pescadería Sorrento','2026-10-10',NULL,'4774',NULL,126000,'TUBO DE CALAMAR M 7 KG x $18000','[{"descripcion":"TUBO DE CALAMAR M","unidad":"kg","cantidad":7,"precio":18000}]',NULL,NULL),
        (27,2,'LUIGI','e60c400d-11dd-4f4f-9849-dd9974f3fc7a','PESCADERIA LUIGI','2026-12-12',NULL,'2791','23',174240,'COLA CAJITA N°1 12 KG x $12000','[{"descripcion":"COLA CAJITA N°1","unidad":"kg","cantidad":12,"precio":12000}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-18'),
        (27,3,'LUIGI','e60c400d-11dd-4f4f-9849-dd9974f3fc7a','PESCADERIA LUIGI','2026-12-14',NULL,'2794','24',1742400,'COLA CAJITA N°1 120 KG x $12000','[{"descripcion":"COLA CAJITA N°1","unidad":"kg","cantidad":120,"precio":12000}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-18'),
        (28,2,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-11-11',NULL,'2398',NULL,1110000,'LANGOSTINO PELADO 60 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500}]',NULL,NULL),
        (28,3,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-11-12',NULL,'4920',NULL,925000,'LANGOSTINO PELADO 50 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":50,"precio":18500}]',NULL,NULL),
        (28,4,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-11-16',NULL,'4932',NULL,740000,'LANGOSTINO PELADO 40 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":40,"precio":18500}]',NULL,NULL),
        (28,5,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-11-20',NULL,'4972',NULL,1110000,'LANGOSTINO PELADO 60 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500}]',NULL,NULL),
        (28,6,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-11-24',NULL,'5000',NULL,925000,'LANGOSTINO PELADO 50 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":50,"precio":18500}]',NULL,NULL),
        (28,7,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-11-27',NULL,'2826',NULL,1308000,'LANGOSTINO PELADO 60 KG x $18500 / COLA DE LANGOSTINO 12 KG x $16500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500},{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":12,"precio":16500}]',NULL,NULL),
        (28,9,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-12-01',NULL,'2715',NULL,1110000,'LANGOSTINO PELADO 60 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500}]',NULL,NULL),
        (28,10,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-12-02',NULL,'2725',NULL,351000,'KANIKAMA 18 KG x $19500','[{"descripcion":"KANIKAMA","unidad":"kg","cantidad":18,"precio":19500}]',NULL,NULL),
        (28,11,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-12-04',NULL,'2746',NULL,1110000,'LANGOSTINO PELADO 60 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500}]',NULL,NULL),
        (28,12,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-12-09',NULL,'2874',NULL,1110000,'LANGOSTINO PELADO 60 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500}]',NULL,NULL),
        (28,13,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-12-11',NULL,'2893',NULL,925000,'LANGOSTINO PELADO 50 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":50,"precio":18500}]',NULL,NULL),
        (28,14,'SUSHI BOOM - MAIPU','c4fb6627-81db-4a9f-96f8-f2a4af396ae6','Sushi Boom - Maipu','2026-12-15',NULL,'5012',NULL,1110000,'LANGOSTINO PELADO 60 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":60,"precio":18500}]',NULL,NULL),
        (29,2,'SUSHI BOOM - PALERMO','84e46293-68ca-449e-b4d9-e0e68e68bbca','Sushi Boom - Palermo','2026-11-16',NULL,'4934',NULL,683700,'LANGOSTINO PELADO 30 KG x $18500 / KANIKAMA 6,6 KG x $19500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":30,"precio":18500},{"descripcion":"KANIKAMA","unidad":"kg","cantidad":6.6,"precio":19500}]',NULL,NULL),
        (29,4,'SUSHI BOOM - PALERMO','84e46293-68ca-449e-b4d9-e0e68e68bbca','Sushi Boom - Palermo','2026-11-26',NULL,'2817',NULL,370000,'LANGOSTINO PELADO 20 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500}]',NULL,NULL),
        (29,5,'SUSHI BOOM - PALERMO','84e46293-68ca-449e-b4d9-e0e68e68bbca','Sushi Boom - Palermo','2026-12-01',NULL,'2717',NULL,741000,'LANGOSTINO PELADO 30 KG x $18500 / COLA DE LANGOSTINO 12 KG x $15500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":30,"precio":18500},{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL),
        (29,7,'SUSHI BOOM - PALERMO','84e46293-68ca-449e-b4d9-e0e68e68bbca','Sushi Boom - Palermo','2026-12-09',NULL,'2876',NULL,370000,'LANGOSTINO PELADO 20 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500}]',NULL,NULL),
        (29,8,'SUSHI BOOM - PALERMO','84e46293-68ca-449e-b4d9-e0e68e68bbca','Sushi Boom - Palermo','2026-12-15',NULL,'5017',NULL,370000,'LANGOSTINO PELADO 20 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500}]',NULL,NULL),
        (30,2,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-11-16',NULL,'4933',NULL,695400,'LANGOSTINO PELADO 30 KG x $18500 / KANIKAMA 7,2 KG x $19500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":30,"precio":18500},{"descripcion":"KANIKAMA","unidad":"kg","cantidad":7.2,"precio":19500}]',NULL,NULL),
        (30,4,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-11-20',NULL,'4973',NULL,568000,'LANGOSTINO PELADO 20 KG x $18500 / COLA DE LANGOSTINO 12 KG x $16500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500},{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":12,"precio":16500}]',NULL,NULL),
        (30,6,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-11-24',NULL,'2801',NULL,555000,'LANGOSTINO PELADO 30 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":30,"precio":18500}]',NULL,NULL),
        (30,7,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-12-01',NULL,'2716',NULL,556000,'LANGOSTINO PELADO 20 KG x $18500 / COLA DE LANGOSTINO 12 KG x $15500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500},{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL),
        (30,9,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-12-04',NULL,'2747',NULL,370000,'LANGOSTINO PELADO 20 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500}]',NULL,NULL),
        (30,10,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-12-10',NULL,'2776',NULL,740000,'LANGOSTINO PELADO 40 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":40,"precio":18500}]',NULL,NULL),
        (30,11,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-12-15',NULL,'5013',NULL,545500,'KANIKAMA 9 KG x $19500 / LANGOSTINO PELADO 20 KG x $18500','[{"descripcion":"KANIKAMA","unidad":"kg","cantidad":9,"precio":19500},{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500}]',NULL,NULL),
        (30,12,'SUSHI BOOM - CABALLITO','ebdec75c-3190-4c7c-84d8-961565b36784','Sushi Boom - Caballito','2026-12-16',NULL,'5035',NULL,370000,'LANGOSTINO PELADO 20 KG x $18500','[{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":20,"precio":18500}]',NULL,NULL),
        (31,2,'ALAMENIA','c5a87935-9700-41f3-a4b5-1088d7369945','ALAMENIA','2026-11-16','2026-11-23','4931',NULL,7560000,'TUBO DE CALAMAR IQF 504 KG x $15000','[{"descripcion":"TUBO DE CALAMAR IQF","unidad":"kg","cantidad":504,"precio":15000}]',NULL,NULL),
        (32,2,'YUME','a23e060f-e50e-4ea0-8656-f3624343cade','YUME','2026-12-15','2026-12-22','638',NULL,232000,'COLA CAJITA 16 KG x $14500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":16,"precio":14500}]',NULL,NULL),
        (34,2,'SEGUNDA','78e7f9db-75a9-4f30-869a-01d599e50256','La Segunda','2026-11-18','2026-11-26','4919','2160',283140,'LANGO PELADO DV 12 KG x $19500','[{"descripcion":"LANGO PELADO DV","unidad":"kg","cantidad":12,"precio":19500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (34,3,'SEGUNDA','78e7f9db-75a9-4f30-869a-01d599e50256','La Segunda','2026-11-26','2026-12-03','2828','2188',551760,'LANGO PELADO DV 12 KG x $19500 / TUBO DE CALAMAR 12 KG x 18500','[{"descripcion":"LANGO PELADO DV","unidad":"kg","cantidad":12,"precio":19500},{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":12,"precio":18500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (34,5,'SEGUNDA','78e7f9db-75a9-4f30-869a-01d599e50256','La Segunda','2026-12-03','2026-12-11','2749','2216',283140,'LANGO PELADO DV 12 KG x $19500','[{"descripcion":"LANGO PELADO DV","unidad":"kg","cantidad":12,"precio":19500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (34,6,'SEGUNDA','78e7f9db-75a9-4f30-869a-01d599e50256','La Segunda','2026-12-10','2026-12-17',NULL,'2240',268620,'TUBO DE CALAMAR 12 KG x 18500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":12,"precio":18500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (35,2,'ISMAEL','769b9aae-c611-421f-9fee-70ce8c46fbec','Ismael','2026-11-02',NULL,'2308',NULL,3720000,'COLA CAJITA 240  KG x $15500','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":240,"precio":15500}]',NULL,NULL),
        (35,3,'ISMAEL','769b9aae-c611-421f-9fee-70ce8c46fbec','Ismael','2026-11-27',NULL,'2831',NULL,1688400,'COLA DE LANGOSTINO 60 KG x $15500 / TUBO DE CALAMAR 48 KG x $15800','[{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":60,"precio":15500},{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":48,"precio":15800}]',NULL,NULL),
        (35,6,'ISMAEL','769b9aae-c611-421f-9fee-70ce8c46fbec','Ismael','2026-12-10',NULL,'2781',NULL,948000,'TUBO DE CALAMAR 60 KG x $15800','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":60,"precio":15800}]',NULL,NULL),
        (36,2,'CLAU - Mte gran','a61cfa22-0795-49ad-afa2-81934305be85','Claudio - Monte Grande','2026-12-16',NULL,'5045',NULL,1018000,'TUBO DE CALAMAR 48 KG x $16500 / LANGOSTINO PELADO 10 KG x $19500 / LANGOSTINO ENTERO 2 KG x $15500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":48,"precio":16500},{"descripcion":"LANGOSTINO PELADO","unidad":"kg","cantidad":10,"precio":19500},{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":2,"precio":15500}]',NULL,NULL),
        (36,5,'CLAU - Mte gran','a61cfa22-0795-49ad-afa2-81934305be85','Claudio - Monte Grande','2026-12-17',NULL,'5052',NULL,456000,'TUBO DE CALAMAR 24 KG x $16500 / LANGOSTINO ENTERO 2 KG x $15500 / COLA DE LANGOSTINO 2 KG x $14500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":24,"precio":16500},{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":2,"precio":15500},{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":2,"precio":14500}]',NULL,NULL),
        (37,2,'MOYA','1f5b99e0-9dda-4f4e-8079-8bb77a43a303','Lucas Moya','2026-11-14',NULL,'4929',NULL,990000,'TUBO DE CALAMAR 60 KG x $16500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":60,"precio":16500}]',NULL,NULL),
        (37,3,'MOYA','1f5b99e0-9dda-4f4e-8079-8bb77a43a303','Lucas Moya','2026-12-05',NULL,'2764',NULL,594000,'TUBO DE CALAMAR 36 KG x $16500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":36,"precio":16500}]',NULL,NULL),
        (38,2,'BBQ','313b46be-be3b-4e52-8321-c3453d80eeb7','Barbacoa','2026-12-10',NULL,'2779',NULL,78400,'F. DE MERLUZA 8 KG x $9800','[{"descripcion":"F. DE MERLUZA","unidad":"kg","cantidad":8,"precio":9800}]',NULL,NULL),
        (38,3,'BBQ','313b46be-be3b-4e52-8321-c3453d80eeb7','Barbacoa','2026-12-16',NULL,'5040',NULL,210000,'F. DE MERLUZA 12 KG x $17500','[{"descripcion":"F. DE MERLUZA","unidad":"kg","cantidad":12,"precio":17500}]',NULL,NULL),
        (39,2,'STA BARB Olivos - Ugarte','7be6ae42-20bb-499d-acd2-26dd1729fbfc','Sta. Barbara - Olivos - Salvador','2026-10-02',NULL,'4726',NULL,2142000,'TUBO DE CALAMAR 126 KG x $17000','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":126,"precio":17000}]',NULL,NULL),
        (39,3,'STA BARB Olivos - Ugarte','7be6ae42-20bb-499d-acd2-26dd1729fbfc','Sta. Barbara - Olivos - Salvador','2026-12-03',NULL,'2736',NULL,486000,'LANGOSTINO ENTERO 36 KG x $13500','[{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":36,"precio":13500}]',NULL,NULL),
        (40,2,'STA BAR Colegiales - Diego','e123bfd5-4f10-4fa3-87ea-6020789070f7','Sta. Barbara - Colegiales - Diego','2026-11-25',NULL,'2809',NULL,864000,'VIEIRA 16 KG x $54000','[{"descripcion":"VIEIRA","unidad":"kg","cantidad":16,"precio":54000}]',NULL,NULL),
        (41,2,'STA BAR Munro - Quique','4e10aa8c-103d-43b2-8819-5b3f51fa245e','Sta. Barbara - Munro - Quique','2026-11-17','2026-11-24','4955',NULL,186000,'TUBO DE CALAMAR 12 KG x $15500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL),
        (41,3,'STA BAR Munro - Quique','4e10aa8c-103d-43b2-8819-5b3f51fa245e','Sta. Barbara - Munro - Quique','2026-12-04','2026-12-12','2724',NULL,186000,'TUBO DE CALAMAR 12 KG x $15500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL),
        (41,4,'STA BAR Munro - Quique','4e10aa8c-103d-43b2-8819-5b3f51fa245e','Sta. Barbara - Munro - Quique','2026-12-16','2026-12-23','5037',NULL,186000,'TUBO DE CALAMAR 12 KG x $15500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL),
        (42,2,'IMPARCIAL','017b8875-2c53-4288-b439-aa08d20d1d3a','El Imparcial','2026-12-04','2026-12-11','2751','2227',580800,'COLA CAJITA N°0 30 KG x $16.000','[{"descripcion":"COLA CAJITA N°0","unidad":"kg","cantidad":30,"precio":16000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (42,3,'IMPARCIAL','017b8875-2c53-4288-b439-aa08d20d1d3a','El Imparcial','2026-12-10','2026-12-17','2783','2252',580800,'COLA CAJITA N°0 30 KG x $16.000','[{"descripcion":"COLA CAJITA N°0","unidad":"kg","cantidad":30,"precio":16000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (43,2,'GLOBO','05c22b61-502b-49ee-85f0-71528a46665b','El Globo','2026-11-21','2026-11-28','4980','2174',290400,'COLA CAJITA 15 KG x $16000','[{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":15,"precio":16000}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (44,2,'NIKKEI','fbcdf97e-642f-484a-a538-ff23b8b6a605','NIKKEI','2026-12-16',NULL,'5041',NULL,188750,'TUBO DE CALAMAR 10 KG x $15500 / COLA CAJITA 2,5 KG x $13500','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":10,"precio":15500},{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":2.5,"precio":13500}]',NULL,NULL),
        (46,2,'FLOR CHINA','472d10fe-4426-49b0-a79d-34a760196845','Florencia China','2026-12-16',NULL,'5026',NULL,1015000,'COLA DE LANGOSTINO 60 KG x $14500 / LANGOSTINO ENTERO 10 KG x $14500','[{"descripcion":"COLA DE LANGOSTINO","unidad":"kg","cantidad":60,"precio":14500},{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":10,"precio":14500}]',NULL,NULL),
        (47,7,'ANA BOLENA','296ae985-1ea0-49b3-9022-5205c5c13e1e','Ana Bolena','2026-12-07','2026-12-14','2853','2236',199650,'ANILLAS DE CALAMAR 10 KG x $16500','[{"descripcion":"ANILLAS DE CALAMAR","unidad":"kg","cantidad":10,"precio":16500}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (48,2,'H.ALMA','da0ff118-0710-4425-a2f0-eb250b583793','Hormiga Negra - Almagro','2026-12-15','2026-12-22','636','2',382360,'TUBO DE CALAMAR 20 KG x $15800','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":20,"precio":15800}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-15'),
        (49,2,'H. SANMI','0a952052-a5ae-4f28-9e5d-8ce74fa5e271','Hormiga Negra - San Miguel','2026-12-14','2026-12-21','628','2267',764720,'Tubo de calamar 40 kg x $15800','[{"descripcion":"Tubo de calamar","unidad":"kg","cantidad":40,"precio":15800}]','El total de la planilla incluye 21% sobre los precios del pedido.',NULL),
        (50,2,'H. CABAL','87b8430a-34be-48db-958e-1b4208d689c7','Hormiga Negra - Caballito','2026-12-15','2026-12-22','637','21',477950,'Tubo de calamar 25 kg x $15800','[{"descripcion":"Tubo de calamar","unidad":"kg","cantidad":25,"precio":15800}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (51,2,'H. CRESPO','51994ff4-72e1-4324-a382-44878be26c45','HORMIGA NEGRA - VILLA CRESPO','2026-12-17','2026-12-24','643','17',191180,'TUBO DE CALAMAR 10 KG x $15800','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":10,"precio":15800}]','El total de la planilla incluye 21% sobre los precios del pedido.',DATE '2026-12-17'),
        (52,2,'H. CAS','6ab99b39-5a55-48b0-8804-5f5ebd7e0782','Hormiga Negra - Caseros','2026-12-14',NULL,NULL,NULL,237000,'TUBO DE CALAMAR 15 KG x $15800','[{"descripcion":"TUBO DE CALAMAR","unidad":"kg","cantidad":15,"precio":15800}]',NULL,NULL),
        (53,2,'BDG - MAST','a472b861-55ed-42a1-9f83-b208f06c4814','Bodegón Maswitch','2026-12-16',NULL,'5032',NULL,340000,'ANILLAS DE CALAMAR 20 KG x $17000','[{"descripcion":"ANILLAS DE CALAMAR","unidad":"kg","cantidad":20,"precio":17000}]',NULL,NULL),
        (54,2,'PESCERIA','2219064d-8e73-42c1-8472-3bad321dc46c','La Pescería','2026-12-03',NULL,'2735',NULL,870000,'LANGOSTINO PELADO Part 60 KG x $14500','[{"descripcion":"LANGOSTINO PELADO Part","unidad":"kg","cantidad":60,"precio":14500}]',NULL,NULL),
        (54,3,'PESCERIA','2219064d-8e73-42c1-8472-3bad321dc46c','La Pescería','2026-12-09',NULL,'2884',NULL,2436000,'LANGOSTINO ENTERO 36 KG x $12500 / COLA CAJITA 36 KG x $13500 / TUBO Part Cortado 60 KG x $10500 / LANGO PELADO Part 60 KG x $14500','[{"descripcion":"LANGOSTINO ENTERO","unidad":"kg","cantidad":36,"precio":12500},{"descripcion":"COLA CAJITA","unidad":"kg","cantidad":36,"precio":13500},{"descripcion":"TUBO Part Cortado","unidad":"kg","cantidad":60,"precio":10500},{"descripcion":"LANGO PELADO Part","unidad":"kg","cantidad":60,"precio":14500}]',NULL,NULL),
        (54,7,'PESCERIA','2219064d-8e73-42c1-8472-3bad321dc46c','La Pescería','2026-12-15',NULL,'5019',NULL,2556000,'LANGO PART 120 KG x $14500 / TUBO DE CALAMAR EN ANILLAS 60 KG x $10500 / TUBO DE CALAMAR IQF 12 KG x $15500','[{"descripcion":"LANGO PART","unidad":"kg","cantidad":120,"precio":14500},{"descripcion":"TUBO DE CALAMAR EN ANILLAS","unidad":"kg","cantidad":60,"precio":10500},{"descripcion":"TUBO DE CALAMAR IQF","unidad":"kg","cantidad":12,"precio":15500}]',NULL,NULL)
    ) AS filas(hoja,fila,origen,cliente_id,nombre,dia,vencimiento,remito,factura,importe,pedido,items,motivo,emision)
    LOOP
        operacion := ('36309fcc-96a9-462f-86cb-202612' || lpad(r.hoja::text,3,'0') || lpad(r.fila::text,3,'0'))::uuid;
        IF EXISTS (SELECT FROM "RevisionesDeuda" WHERE "Id"=operacion) THEN CONTINUE; END IF;
        SELECT "Id","DiasPlazoPago" INTO cliente,plazo FROM "Clientes"
        WHERE "Id"=r.cliente_id::uuid AND trim("Nombre")=trim(r.nombre) AND "Activo" FOR SHARE;
        IF cliente IS NULL OR plazo IS NULL OR plazo NOT BETWEEN 0 AND 3650 THEN
            RAISE WARNING 'Ficha no verificada en % fila %', r.origen,r.fila;
            CONTINUE;
        END IF;
        fecha := r.dia::date;
        vence := coalesce(r.vencimiento::date,fecha+plazo);
        IF fecha > DATE '2026-12-19' OR vence < fecha OR r.importe <= 0 THEN
            RAISE WARNING 'Fechas o monto a revisar en % fila %',r.origen,r.fila;
            CONTINUE;
        END IF;

        libre := NULL;
        externa := r.factura;
        IF r.emision IS NOT NULL THEN
            -- Nunca convertir una factura libre faltante, duplicada o rectificada en deuda manual.
            SELECT (array_agg(f."Id"))[1] INTO libre
            FROM "ComprobantesFiscales" f
            WHERE f."Ambiente"='production' AND f."Tipo"=1 AND f."Estado"='autorizado'
              AND f."Origen"='libre' AND f."VentaId" IS NULL AND f."ClienteId"=cliente
              AND f."Numero"=r.factura::bigint AND f."Fecha"=r.emision AND f."Total"=r.importe
            HAVING count(*)=1;
            IF libre IS NULL OR EXISTS (SELECT FROM "Cobranzas" WHERE "FacturaLibreId"=libre)
                OR EXISTS (SELECT FROM "ComprobantesFiscales" WHERE "ComprobanteOrigenId"=libre
                           AND "Estado"='autorizado') THEN
                RAISE WARNING 'Factura libre no disponible en % fila %',r.origen,r.fila;
                CONTINUE;
            END IF;
            externa := NULL;
        END IF;

        -- Repetir el control al desplegar, incluyendo fichas ya saldadas o anuladas.
        IF EXISTS (
            SELECT FROM (
                SELECT c."FechaOperacion" dia,c."Monto" importe,c."RemitoExterno" rem,c."FacturaExterna" fc
                FROM "Cobranzas" c WHERE c."ClienteId"=cliente
                UNION ALL
                SELECT v."FechaEntrega",v."Total",v."NroRemito",v."NroFactura"
                FROM "Ventas" v WHERE v."ClienteId"=cliente
                UNION ALL
                SELECT f."Fecha",f."Total",NULL,f."Numero"::text
                FROM "ComprobantesFiscales" f
                LEFT JOIN "Cobranzas" d ON d."FacturaLibreId"=f."Id"
                WHERE f."Id" IS DISTINCT FROM libre AND f."Estado"='autorizado' AND f."Tipo"=1 AND f."Ambiente"='production'
                  AND (f."ClienteId"=cliente OR d."ClienteId"=cliente OR (f."ClienteId" IS NULL AND
                    (f."Numero"::text=r.factura OR (f."Total"=r.importe AND abs(f."Fecha"-fecha)<=7))))
            ) op
            WHERE (op.dia=fecha AND op.importe=r.importe)
               OR (ltrim(substring(trim(op.rem) from '[0-9]+$'),'0')=r.remito)
               OR (ltrim(substring(trim(op.fc) from '[0-9]+$'),'0')=r.factura)
               OR (op.importe=r.importe AND abs(op.dia-fecha)<=7 AND op.rem IS NULL AND op.fc IS NULL)
        ) THEN
            RAISE WARNING 'Posible duplicado omitido en % fila %',r.origen,r.fila;
            CONTINUE;
        END IF;
        deuda := gen_random_uuid();
        datos := jsonb_build_object(
            'operacionId',operacion,'clienteId',cliente,'fechaOperacion',fecha,'vencimiento',vence,
            'total',r.importe,'remito',r.remito,'factura',externa,'facturaId',libre,'items',r.items::jsonb,
            'historicos','[]'::jsonb,'observaciones',r.pedido,'motivo',r.motivo,
            'fuente','Cuentas corrientes KIMAR 2026','hoja',r.origen,'fila',r.fila
        )::text;
        INSERT INTO "Cobranzas"
            ("Id","ClienteId","FechaOperacion","Fecha","Monto","FormaPago","Estado","FechaCreacion",
             "Observaciones","FacturaLibreId","RemitoExterno","FacturaExterna","DetalleExterno","PagadoHistorico","RevisionId")
        VALUES (deuda,cliente,fecha,vence,r.importe,'','pendiente',now(),
                r.pedido,libre,r.remito,externa,datos,0,operacion);
        INSERT INTO "RevisionesDeuda" ("Id","CobranzaId","UsuarioId","Registro","Datos")
        VALUES (operacion,deuda,'00000000-0000-0000-0000-000000000000',now(),datos);
    END LOOP;
END $cuentas$;

-- El 18/12 Caballito aún no tenía ficha. Corregir la operación existente, sin emitir otro remito.
DO $remito$
DECLARE
    maipu constant uuid := 'c4fb6627-81db-4a9f-96f8-f2a4af396ae6';
    caballito constant uuid := 'ebdec75c-3190-4c7c-84d8-961565b36784';
    venta_id constant uuid := '2bdd1814-8523-4c66-bfe5-311ba5be9043';
    cobranza_id constant uuid := '06dff850-6b16-4612-822c-c5725a1a826b';
    venta "Ventas"%ROWTYPE;
    deuda "Cobranzas"%ROWTYPE;
BEGIN
    IF NOT EXISTS (SELECT FROM "Ventas" WHERE "Id"=venta_id AND "ClienteId"=maipu)
        THEN RETURN; END IF;
    LOCK TABLE "Cobranzas" IN SHARE ROW EXCLUSIVE MODE;
    SELECT * INTO venta FROM "Ventas" WHERE "Id"=venta_id AND "PedidoId" IS NULL AND "NroRemito"='00002-00000013'
        AND "ClienteId"=maipu AND "FechaEntrega"=DATE '2026-12-18' AND "Total"=370000 FOR UPDATE;
    IF venta."Id" IS NULL OR venta."Estado"<>'debe' OR venta."AnuladaEn" IS NOT NULL
        OR venta."CreditoAplicado"<>0 OR venta."EmitirFactura" OR venta."NroFactura" IS NOT NULL
        OR (SELECT count(*) FROM "Ventas" WHERE "NroRemito"='00002-00000013')<>1
        OR EXISTS (SELECT FROM "ComprobantesFiscales" WHERE "VentaId"=venta."Id")
        OR NOT EXISTS (SELECT FROM "Clientes" WHERE "Id"=caballito AND "Nombre"='Sushi Boom - Caballito' AND "Activo" FOR SHARE)
        OR NOT EXISTS (SELECT FROM "Clientes" WHERE "Id"=maipu AND "Nombre"='Sushi Boom - Maipu' FOR SHARE)
        OR EXISTS (SELECT FROM "Ventas" WHERE "ClienteId"=caballito AND "FechaEntrega"=venta."FechaEntrega" AND "Total"=venta."Total")
        OR EXISTS (SELECT FROM "Cobranzas" WHERE "ClienteId"=caballito AND
            (("FechaOperacion"=venta."FechaEntrega" AND "Monto"=venta."Total")
             OR ltrim(substring(trim("RemitoExterno") from '[0-9]+$'),'0')='13')) THEN
        RAISE WARNING 'Revisar venta del remito 13. No se reasignó.';
        RETURN;
    END IF;
    SELECT * INTO deuda FROM "Cobranzas" WHERE "Id"=cobranza_id AND "VentaId"=venta."Id" FOR UPDATE;
    IF deuda."Id" IS NULL OR (SELECT count(*) FROM "Cobranzas" WHERE "VentaId"=venta."Id")<>1
        OR deuda."ClienteId"<>maipu OR deuda."Estado"<>'pendiente' OR deuda."Monto"<>venta."Total"
        OR deuda."PagadoHistorico"<>0 OR deuda."FechaCobro" IS NOT NULL OR deuda."FacturaLibreId" IS NOT NULL
        OR EXISTS (SELECT FROM "ImputacionesPago" WHERE "CobranzaId"=deuda."Id") THEN
        RAISE WARNING 'Revisar cobranza del remito 13. No se reasignó.';
        RETURN;
    END IF;
    UPDATE "Ventas" SET "ClienteId"=caballito WHERE "Id"=venta."Id";
    UPDATE "Cobranzas" SET "ClienteId"=caballito WHERE "Id"=deuda."Id";
END $remito$;
