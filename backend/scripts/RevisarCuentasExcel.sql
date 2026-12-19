-- Solo lectura. Limitar la salida a las fichas candidatas y a coincidencias concretas de las planillas.
-- Ejecutar como una única consulta y guardar la única celda JSON.
WITH excel(hoja, fila, fecha, importe, rem, fc) AS (VALUES
    (1,2,DATE '2026-12-15',207200,5008,NULL),
    (1,3,DATE '2026-12-18',256500,6,NULL),
    (2,2,DATE '2026-12-15',680800,5009,NULL),
    (3,2,DATE '2026-12-08',236800,2861,NULL),
    (4,2,DATE '2026-12-15',207200,5006,NULL),
    (5,2,DATE '2026-12-15',266400,5007,NULL),
    (6,2,DATE '2026-12-15',670900,5010,NULL),
    (7,2,DATE '2026-12-15',325600,5003,NULL),
    (8,2,DATE '2026-12-15',296000,5005,NULL),
    (9,2,DATE '2026-12-15',236800,5004,NULL),
    (10,2,DATE '2026-12-15',493300,5011,NULL),
    (11,2,DATE '2026-12-15',937750,5001,9),
    (11,3,DATE '2026-12-16',937750,5036,14),
    (11,4,DATE '2026-12-18',562650,8,18),
    (12,2,DATE '2026-12-15',788920,5002,1),
    (12,4,DATE '2026-12-18',964370,4,11),
    (17,2,DATE '2026-12-09',580800,2873,2251),
    (17,3,DATE '2026-12-16',1548800,5029,15),
    (19,2,DATE '2026-12-16',428340,5028,16),
    (20,2,DATE '2026-12-18',571120,5,12),
    (21,2,DATE '2026-12-17',1052700,NULL,7),
    (22,2,DATE '2026-11-20',471900,4976,2171),
    (22,3,DATE '2026-11-24',629200,4986,2178),
    (22,4,DATE '2026-11-27',314600,2835,2195),
    (22,5,DATE '2026-11-30',629200,NULL,2204),
    (22,6,DATE '2026-12-02',526350,2732,2219),
    (22,7,DATE '2026-12-05',701800,2761,2234),
    (22,8,DATE '2026-12-09',701800,2870,2247),
    (22,9,DATE '2026-12-14',701800,2800,2268),
    (22,10,DATE '2026-12-16',701800,5027,10),
    (23,2,DATE '2026-11-27',157300,2836,2196),
    (23,3,DATE '2026-12-01',629200,2851,2205),
    (23,4,DATE '2026-12-05',701800,2763,2233),
    (23,5,DATE '2026-12-11',526350,2888,2261),
    (23,6,DATE '2026-12-14',701800,2800,2269),
    (24,2,DATE '2026-12-03',420000,2738,NULL),
    (25,2,DATE '2026-09-09',2586000,4556,NULL),
    (25,6,DATE '2026-09-30',5676000,4707,NULL),
    (25,12,DATE '2026-11-18',3558000,4965,NULL),
    (26,4,DATE '2026-10-10',126000,4774,NULL),
    (27,2,DATE '2026-12-12',174240,2791,23),
    (27,3,DATE '2026-12-14',1742400,2794,24),
    (28,2,DATE '2026-11-11',1110000,2398,NULL),
    (28,3,DATE '2026-11-12',925000,4920,NULL),
    (28,4,DATE '2026-11-16',740000,4932,NULL),
    (28,5,DATE '2026-11-20',1110000,4972,NULL),
    (28,6,DATE '2026-11-24',925000,5000,NULL),
    (28,7,DATE '2026-11-27',1308000,2826,NULL),
    (28,9,DATE '2026-12-01',1110000,2715,NULL),
    (28,10,DATE '2026-12-02',351000,2725,NULL),
    (28,11,DATE '2026-12-04',1110000,2746,NULL),
    (28,12,DATE '2026-12-09',1110000,2874,NULL),
    (28,13,DATE '2026-12-11',925000,2893,NULL),
    (28,14,DATE '2026-12-15',1110000,5012,NULL),
    (28,15,DATE '2026-12-18',1110000,12,NULL),
    (29,2,DATE '2026-11-16',683700,4934,NULL),
    (29,4,DATE '2026-11-26',370000,2817,NULL),
    (29,5,DATE '2026-12-01',741000,2717,NULL),
    (29,7,DATE '2026-12-09',370000,2876,NULL),
    (29,8,DATE '2026-12-15',370000,5017,NULL),
    (30,2,DATE '2026-11-16',695400,4933,NULL),
    (30,4,DATE '2026-11-20',568000,4973,NULL),
    (30,6,DATE '2026-11-24',555000,2801,NULL),
    (30,7,DATE '2026-12-01',556000,2716,NULL),
    (30,9,DATE '2026-12-04',370000,2747,NULL),
    (30,10,DATE '2026-12-10',740000,2776,NULL),
    (30,11,DATE '2026-12-15',545500,5013,NULL),
    (30,12,DATE '2026-12-16',370000,5035,NULL),
    (30,13,DATE '2026-12-18',370000,13,NULL),
    (31,2,DATE '2026-11-16',7560000,4931,NULL),
    (32,2,DATE '2026-12-15',232000,638,NULL),
    (33,2,DATE '2026-12-17',283140,2,6),
    (33,3,DATE '2026-12-18',551760,9,19),
    (34,2,DATE '2026-11-18',283140,4919,2160),
    (34,3,DATE '2026-11-26',551760,2828,2188),
    (34,5,DATE '2026-12-03',283140,2749,2216),
    (34,6,DATE '2026-12-10',268620,NULL,2240),
    (34,7,DATE '2026-12-17',551760,1,4),
    (35,2,DATE '2026-11-02',3720000,2308,NULL),
    (35,3,DATE '2026-11-27',1688400,2831,NULL),
    (35,6,DATE '2026-12-10',948000,2781,NULL),
    (36,2,DATE '2026-12-16',1018000,5045,NULL),
    (36,5,DATE '2026-12-17',456000,5052,NULL),
    (36,8,DATE '2026-12-18',396000,17,NULL),
    (37,2,DATE '2026-11-14',990000,4929,NULL),
    (37,3,DATE '2026-12-05',594000,2764,NULL),
    (38,2,DATE '2026-12-10',78400,2779,NULL),
    (38,3,DATE '2026-12-16',210000,5040,NULL),
    (39,2,DATE '2026-10-02',2142000,4726,NULL),
    (39,3,DATE '2026-12-03',486000,2736,NULL),
    (39,4,DATE '2026-12-18',1512000,10,NULL),
    (40,2,DATE '2026-11-25',864000,2809,NULL),
    (41,2,DATE '2026-11-17',186000,4955,NULL),
    (41,3,DATE '2026-12-04',186000,2724,NULL),
    (41,4,DATE '2026-12-16',186000,5037,NULL),
    (42,2,DATE '2026-12-04',580800,2751,2227),
    (42,3,DATE '2026-12-10',580800,2783,2252),
    (42,4,DATE '2026-12-18',580800,11,20),
    (43,2,DATE '2026-11-21',290400,4980,2174),
    (44,2,DATE '2026-12-16',188750,5041,NULL),
    (45,2,DATE '2026-12-17',222000,3,NULL),
    (46,2,DATE '2026-12-16',1015000,5026,NULL),
    (47,7,DATE '2026-12-07',199650,2853,2236),
    (48,2,DATE '2026-12-15',382360,636,2),
    (49,2,DATE '2026-12-14',764720,628,2267),
    (50,2,DATE '2026-12-15',477950,637,21),
    (51,2,DATE '2026-12-17',191180,643,17),
    (52,2,DATE '2026-12-14',237000,NULL,NULL),
    (53,2,DATE '2026-12-16',340000,5032,NULL),
    (54,2,DATE '2026-12-03',870000,2735,NULL),
    (54,3,DATE '2026-12-09',2436000,2884,NULL),
    (54,7,DATE '2026-12-15',2556000,5019,NULL)
), fichas AS (
    SELECT c."Id" id, c."Nombre" nombre, c."Activo" activo, c."DiasPlazoPago" plazo, g."Nombre" grupo
    FROM public."Clientes" c
    LEFT JOIN public."MiembrosCobranza" m ON m."ClienteId" = c."Id" AND m."Hasta" IS NULL
    LEFT JOIN public."GruposCobranza" g ON g."Id" = m."GrupoCobranzaId"
    WHERE translate(lower(concat_ws(' ', c."Nombre", c."RazonSocial",g."Nombre")), 'áéíóúÁÉÍÓÚ','aeiouaeiou')
      ~ 'fabric|quatro|honorio|cachimayo|pibe|costa 7070|penaloza|peñaloza|sushi|boom|maipu|bouquet|gazzo|sorrento|luigi|alamen|aleman|yume|daimus|segunda|ismael|claudio|moya|barbacoa|barbara|ugarte|imparcial|globo|nikkei|moncada|florencia|bolena|hormiga|bodegon mas|pescer|patio de los lecheros|shumi|arroz partido|perseo|milbrand|boada|samtacaterina'
), operaciones AS (
    SELECT c."ClienteId" cliente, 'manual' tipo, c."FechaOperacion" fecha, c."Monto" importe,
           c."RemitoExterno" rem, c."FacturaExterna" fc, c."Estado" estado
    FROM public."Cobranzas" c WHERE c."VentaId" IS NULL AND c."FacturaLibreId" IS NULL
    UNION ALL
    SELECT v."ClienteId",'venta',v."FechaEntrega",v."Total",v."NroRemito",v."NroFactura",
           CASE WHEN v."AnuladaEn" IS NOT NULL THEN 'anulada' ELSE v."Estado" END
    FROM public."Ventas" v
    UNION ALL
    SELECT coalesce(d."ClienteId",f."ClienteId"),'factura ' || f."Origen",f."Fecha",f."Total",
           d."RemitoExterno",f."Numero"::text,
           CASE WHEN d."Id" IS NULL THEN 'sin vínculo directo' ELSE d."Estado" END
    FROM public."ComprobantesFiscales" f LEFT JOIN public."Cobranzas" d ON d."FacturaLibreId"=f."Id"
    WHERE f."Tipo"=1 AND f."Ambiente"='production' AND f."Estado"='autorizado'
), coincidencias AS (
    SELECT e.hoja,e.fila,o.tipo,o.cliente,c."Nombre" nombre,o.fecha,o.importe,o.rem,o.fc,o.estado
    FROM excel e JOIN operaciones o ON
        (o.importe=e.importe AND abs(o.fecha-e.fecha)<=7)
        OR (o.importe=e.importe AND e.rem::text=ltrim(substring(trim(o.rem) from '[0-9]+$'),'0'))
        OR (e.fc::text=ltrim(substring(trim(o.fc) from '[0-9]+$'),'0') AND (o.importe=e.importe OR abs(o.fecha-e.fecha)<=7))
        OR (e.rem::text=ltrim(substring(trim(o.rem) from '[0-9]+$'),'0') AND abs(o.fecha-e.fecha)<=3)
    LEFT JOIN public."Clientes" c ON c."Id"=o.cliente
)
SELECT json_build_object('exportado',now(),
    'remito13', coalesce((SELECT json_agg(json_build_object(
        'venta',v."Id",'cliente',v."ClienteId",'estado',v."Estado",'anulada',v."AnuladaEn" IS NOT NULL,
        'pedido',v."PedidoId",'clientePedido',p."ClienteId",
        'ventasPedido',(SELECT count(*) FROM public."Ventas" w WHERE w."PedidoId"=v."PedidoId"),
        'credito',v."CreditoAplicado",'emitir',v."EmitirFactura",'facturada',v."NroFactura" IS NOT NULL,
        'fiscales',(SELECT count(*) FROM public."ComprobantesFiscales" f WHERE f."VentaId"=v."Id"),
        'cobranzas',(SELECT json_agg(json_build_object('id',c."Id",'cliente',c."ClienteId",
            'estado',c."Estado",'monto',c."Monto",'historico',c."PagadoHistorico",
            'imputaciones',(SELECT count(*) FROM public."ImputacionesPago" i WHERE i."CobranzaId"=c."Id")))
            FROM public."Cobranzas" c WHERE c."VentaId"=v."Id")))
        FROM public."Ventas" v LEFT JOIN public."Pedidos" p ON p."Id"=v."PedidoId"
        WHERE v."NroRemito"='00002-00000013' AND v."FechaEntrega"=DATE '2026-12-18'
          AND v."Total"=370000),'[]'::json),
    'fichas',coalesce((SELECT json_agg(f ORDER BY nombre) FROM fichas f),'[]'::json),
    'coincidencias',coalesce((SELECT json_agg(m ORDER BY hoja,fila) FROM coincidencias m),'[]'::json)
)::text AS revision;
