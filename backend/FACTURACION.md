# Facturación ARCA

## Ampliación de facturas libres: datos de emisión

Las facturas libres admiten conceptos Productos (1, predeterminado), Servicios (2) y Productos y servicios (3), en PES e IVA 21%. Servicios y mixtos requieren `servicioDesde`, `servicioHasta` y `vencimientoPago` (no anterior a la fecha de emisión). Su ventana de fecha es de ±10 días; Productos conserva la validación existente de ±5 días y mismo mes. No se renuevan fechas confirmadas durante reintentos.

`POST /api/facturacion/libres/preview` recibe además `emision: {concepto, servicioDesde?, servicioHasta?, vencimientoPago?, actividades?: [{id,descripcion,orden}]}`. Se guarda en `DatosJson` y se devuelve dentro de `datos.emision`. Los históricos sin este objeto se interpretan como Productos sin actividades: no requiere migración ni regenerar archivos anteriores.

`GET /api/facturacion/actividades?comprobanteId=...` consulta `FEParamGetActividades` con las credenciales del emisor/ambiente efectivo (el comprobante original en correcciones/reemplazos). Requiere admin/gestor. La carga precarga la primera actividad por orden de ARCA, permite quitarla o agregar otras, y distingue una lista vacía de una consulta fallida. La revisión valida los identificadores seleccionados contra ARCA y guarda las descripciones oficiales; las NC conservan las actividades históricas. Una respuesta de actividades que contiene únicamente el código 602 (sin resultados) se interpreta como catálogo vacío; otros errores siguen siendo errores. En homologación se informa que se puede continuar la prueba sin actividades. Nunca se consultan las credenciales ni el catálogo de producción como fallback. No se implementan remitos electrónicos de regímenes especiales.

Las NC conservan concepto, actividades y período. Para una NC de servicios, `POST /api/facturacion/{id}/nota-credito` exige `vencimientoPago`, presentado para revisión en el diálogo de confirmación; no se reutiliza silenciosamente un vencimiento anterior a su fecha. Las correcciones de NC solo permiten cambiar este vencimiento, fecha y observaciones, conservando los demás datos fiscales originales.

El formulario libre tiene secciones plegables inicialmente abiertas, fecha/observaciones arriba y selector Kg/Unidades/Otras unidades. Conserva unidades históricas adicionales. La revisión muestra una tabla de ítems y totales separados. El PDF incluye concepto, período, actividades y observaciones. El alta desde Ventas sigue limitada a Productos.

Implementación inicial: facturas A y notas de crédito A totales, bienes nacionales en PES, precios netos e IVA 21%. No importa ni factura operaciones históricas. Las ventas sin emisión conservan su importe y remito.

## Configuración

La API lee estas variables (reiniciar el servicio tras cambiarlas). La SAS es el único emisor. ARCA_ENVIRONMENT define el ambiente inicial; después de guardar desde Configuración, prevalece el ambiente persistido en la base. Ver [puesta en marcha de KIMAR SAS y switch de ambiente](FACTURACION-SAS.md).

```text
ARCA_ENVIRONMENT=homologation
Facturacion__ReintentoMinutos=15
Facturacion__Emisores__sas__Cuit=30719717485
Facturacion__Emisores__sas__RazonSocial=TESOROS MARINOS
Facturacion__Emisores__sas__Domicilio=Miller 2232, piso 1, departamento D, CABA, CP 1431
Facturacion__Emisores__sas__IngresosBrutos=<inscripción>
Facturacion__Emisores__sas__InicioActividades=<AAAA-MM-DD confirmado>
Facturacion__Emisores__sas__homologation__PuntoVenta=<punto de pruebas SAS>
Facturacion__Emisores__sas__homologation__CertificadoPath=/run/secrets/arca-test.crt
Facturacion__Emisores__sas__homologation__ClavePrivadaPath=/run/secrets/arca-test.key
Facturacion__Emisores__sas__production__PuntoVenta=<punto habilitado>
Facturacion__Emisores__sas__production__CertificadoPath=/run/secrets/arca-prod.crt
Facturacion__Emisores__sas__production__ClavePrivadaPath=/run/secrets/arca-prod.key
```

Certificado X.509 y clave privada RSA en PEM, con permisos restringidos al proceso. Nunca cargar secretos en el frontend o Git. Registrar la asociación al servicio `wsfe` y un punto de venta para Web Services. Los valores son propios de cada ambiente; homologación no habilita producción. Sin configuración, la pantalla informa qué falta y no inventa credenciales.

Alternativa para Railway: definir `Facturacion__Emisores__sas__homologation__CertificadoPem` y `Facturacion__Emisores__sas__homologation__ClavePrivadaPem` con el contenido completo de cada archivo, conservando encabezados y saltos de línea reales. Se leen directamente en memoria, sin crear archivos en el contenedor. Ambas variables deben estar completas; tienen prioridad sobre las rutas. No se mezclan un PEM y un archivo ni se toman credenciales de otro ambiente. Para producción se usan las mismas variables bajo `production`. Ver [secuencia de pruebas en Railway](FACTURACION-RAILWAY.md).

El único emisor es TESOROS MARINOS (SAS), con marca KIMAR. La configuración usa exclusivamente `Facturacion__Emisores__sas__...`; la antigua variable FACTURACION_EMISOR_ACTIVO ya no selecciona emisores. El switch solo cambia el ambiente. Al 15/12/2026 ya se emiten facturas libres reales en producción. Todo cambio debe preservar la base, los comprobantes y sus PDF. Ver FACTURACION-RAILWAY.md. Se mantiene el alcance de FC A y NC A comunes.

## Persistencia y despliegue

Aplicar la migración `AddFacturacionArca` mediante el mecanismo existente (la API migra al arrancar). Desplegar backend antes de web. Respaldar base y volumen de archivos antes del despliegue. No ejecutar migraciones de reversión si existen comprobantes emitidos.

Los PDF se guardan bajo `Storage:UploadsPath/fiscal/{ambiente}/{cuit}`. El volumen debe persistir entre despliegues y respaldarse junto con PostgreSQL. Las descargas requieren autenticación; los documentos fiscales no se cargan ni borran por el endpoint genérico de adjuntos.

El formato A4 incorpora el logo del login como recurso del backend, cabecera fiscal, bloque de receptor, tabla con precios netos e IVA, totales destacados y cierre con CAE/QR. Las filas normales se mantienen completas y las descripciones mayores que una página se continúan; se repiten cabecera y numeración de página. El diseño se aplica a los PDF generados desde el despliegue: los archivos ya guardados conservan su formato hasta una regeneración, sin volver a solicitar autorización a ARCA.

Una venta de homologación también afecta stock y cuenta corriente en la base donde se registra. Para la fase de pruebas actual, el usuario autorizó usar el entorno y la base existentes de Railway con esos efectos. Al comenzar operación real, separar las pruebas de esa base. Usar un punto de venta dedicado a esta integración; los locks PostgreSQL coordinan instancias que comparten esta base, no otros programas emisores independientes.

## Operación

- Cliente: preferencia de factura y datos fiscales. Venta: selector Sí/No, revisión de descripciones, receptor y total; confirmación obligatoria.
- Después de registrar, las ventas con factura muestran «Generando factura» y consultan su estado cada 1,5 segundos durante hasta 30 segundos. Al autorizarse, requerir revisión o vencer la espera, vuelven al listado de ventas con el resultado. La espera solo consulta; no reenvía la venta ni cambia los reintentos del backend. Sin factura se vuelve directamente al listado. Las tarjetas fiscales muestran cabecera, estado con color y descarga del PDF; los errores operativos quedan en un detalle desplegable.
- Un borrador revisado queda vinculado al contenido de la venta y al emisor/ambiente. Cambios posteriores exigen una nueva revisión.
- La confirmación guarda venta, cobranzas, stock y solicitud en una transacción. El worker detecta nuevas solicitudes cada 15 segundos; errores transitorios se reintentan cada 15 minutos, configurables, sin límite de intentos.
- La venta continúa por preparación, entrega y cobranza durante una caída. Facturación muestra pendientes, último error, próximo intento y alerta tras una hora.
- Una emisión incierta se consulta antes de reenviarla; la serie no avanza hasta resolver su número. Datos rechazados o configuración inválida requieren intervención. Las fechas vencidas no se cambian silenciosamente.
- Admin y gestor pueden anular desde Ventas. La opción «Anular la venta» de Facturación abre el mismo asistente. La corrección exclusivamente fiscal conserva la venta y la deuda y permite emitir un reemplazo.
- La confirmación cancela la deuda, revierte las imputaciones y libera el dinero como saldo disponible. Una factura vigente genera una NC total en la misma transacción local. ARCA se procesa en segundo plano. Revisar alertas en Ventas ante rechazo o conciliación pendiente.
- La mercadería se informa por producto y calidad. Solo lo recuperado y apto vuelve al stock. El resto puede quedar pendiente o registrarse como pérdida. Un reintegro monetario requiere un registro financiero independiente.
- Las NC de anulación históricas ya autorizadas se identifican sin generar pagos, devoluciones ni nuevas emisiones. Antes de intervenir en esos casos conciliar imputaciones, ajustes de stock y reintegros anteriores con sus respaldos.
- Las comisiones de Luciano y Manolo son de $500 por kg y se habilitan proporcionalmente al cobro bruto de la venta. Las liquidaciones y anticipos se guardan con detalle histórico; una anulación comercial genera un ajuste recuperable si ya se liquidó, y una corrección exclusivamente fiscal conserva la comisión. Ver `COMISIONES.md`.
- Un error al crear el PDF reintenta solo el documento; nunca vuelve a emitir la factura.

## Interfaces

### Facturas libres

Desde Facturación → «Nueva factura libre», admin y gestor pueden emitir FC A sin pedido ni venta. Se mantiene el alcance de bienes en PES, precios netos e IVA 21%. Cliente y productos son referencias opcionales: se autocompletan al seleccionarlos y todos los datos se pueden editar para el comprobante sin cambiar las fichas. Quitar el cliente conserva sus datos. Cambiar un producto a «Ítem libre» limpia descripción y precio, restablece cantidad 1 y unidad kg, y elimina la referencia al producto. Los receptores y productos manuales no se incorporan automáticamente al catálogo.

La carga exige revisión del backend y confirmación explícita. No hay borradores recuperables para terminar otro día: las revisiones técnicas no aparecen en el listado ni entran al worker. La confirmación usa un UUID idempotente y una revisión inmutable, del mismo usuario y de hasta 24 horas, con fecha y configuración fiscal vigentes. La web conserva en la sesión de la pestaña el identificador de una confirmación cuya respuesta pudo perderse, para recuperar la misma operación después de recargar. No modifica una fecha vencida automáticamente.

Las libres no crean ventas, deuda, cobranzas, comisiones ni movimientos de stock. Sus estados, conciliación y PDF usan el mismo circuito que las ventas. Admin y gestor pueden corregir solicitudes rechazadas o que requieren atención, siempre sin número reservado; las emisiones inciertas deben conciliarse primero. La NC total permite «anular factura» o «corregir y refacturar». Un reemplazo requiere NC autorizada por corrección, admite editar receptor e ítems y conserva el emisor/ambiente original. La NC conserva los ítems y receptor originales. No se permite una segunda NC total ni un segundo reemplazo para el mismo comprobante.

Endpoints:

- `POST /api/facturacion/libres/preview`: `clienteId?`, `receptor`, `fecha`, `items[{productoId?,descripcion,unidad,cantidad,precioUnitario}]`, `observaciones?`. Para corrección/reemplazo: `comprobanteId` y `accion` (`corregir` o `reemplazar`). Devuelve `ComprobanteFiscalDto` con la revisión calculada.
- `POST /api/facturacion/libres`: `{revisionId, operacionId}`. Devuelve 202 con el comprobante encolado, o recupera el resultado de la misma operación. Un UUID no se puede reutilizar con otra revisión o usuario.
- El listado admite `origen=venta|libre` y `receptor` (razón social/CUIT), además de sus filtros anteriores. El DTO incorpora `origen` y `clienteId`; los ítems conservan `productoId` opcional.

Persistencia: aplicar `AddFacturasLibres` antes de desplegar web. Los comprobantes existentes, incluso revisiones sin venta, reciben origen `venta`. `ClienteId` pasa a ser nullable. Para libres, `ComprobantesFiscales` conserva columnas de receptor, moneda, importes, usuario, confirmación y relaciones; `RenglonesFiscalesLibres` conserva cantidades, precios, unidad, descripción, producto opcional e impuestos. `DatosJson` sigue siendo la copia histórica para emisión/PDF. Se actualizan juntos en una transacción; las correcciones dejan el estado anterior y usuario en `IntentosFiscales`, además de su revisión. La distribución de centavos de IVA se hace en orden de renglón para que coincida con el IVA total enviado a ARCA.

Para estadísticas excluir revisiones mediante `Origen = 'libre' AND ConfirmadoEn IS NOT NULL`; para importes efectivamente facturados agregar `Estado = 'autorizado'`, separar ambiente y emisor y restar las NC (`Tipo = 3`). No sumar las revisiones ni descartar la factura original de una cadena: factura + NC + reemplazo expresa el neto fiscal. Ejemplo de consulta mensual:

```sql
SELECT "Ambiente", "CuitEmisor", date_trunc('month', "Fecha") AS mes,
       SUM(CASE WHEN "Tipo" = 3 THEN -"Total" ELSE "Total" END) AS total_neto_fiscal
FROM "ComprobantesFiscales"
WHERE "Origen" = 'libre' AND "ConfirmadoEn" IS NOT NULL AND "Estado" = 'autorizado'
GROUP BY "Ambiente", "CuitEmisor", date_trunc('month', "Fecha");
```

El detalle relacional permite agrupar por producto o descripción/unidad para ítems libres. Respaldar base y archivos antes del despliegue; no revertir la migración después de emitir libres. Esta funcionalidad no habilita tipos fiscales nuevos ni requiere cambiar el punto de venta.

`/api/facturacion`: configuración pública sin secretos, preview, listado paginado (50), detalle, historial de intentos y PDF. Acciones por comprobante: `reintentar`, `corregir`, `nota-credito`, `reemplazar`.

El alta de venta agrega `emitirFactura`, `borradorFiscalId` y `operacionId` (UUID idempotente). Devuelve ID y estado fiscal inicial. La venta expone IVA, crédito aplicado y estado fiscal. El backend protege los datos comerciales de ventas con solicitud fiscal, incluso antes de la autorización.

## Validación

```powershell
# Exclusivamente servidor temporal aislado; las pruebas crean/eliminan sus propias bases kimar_fiscal_test_*.
$env:KIMAR_TEST_DB='Host=127.0.0.1;Port=55439;Username=postgres;Database=postgres'
dotnet test backend/KimarApi.Tests/KimarApi.Tests.csproj
```

Sin `KIMAR_TEST_DB`, las pruebas de integración se marcan inconclusas. Los tests usan PostgreSQL real y un doble de ARCA; no contactan servicios fiscales. Cubren migraciones, idempotencia, concurrencia de locks, respuesta perdida, reintentos sin límite, rechazo, borradores obsoletos, NC, reemplazo con emisor original y PDF/QR.

Se verificó compilación backend, build web y 10 pruebas. Falta validar punta a punta con certificados reales de homologación antes de habilitar producción; tampoco se realizó una emisión productiva. Los tickets WSAA se conservan en memoria y se renuevan antes del vencimiento: un reinicio exige autenticación nuevamente. Certificados, autorizaciones, tipos fiscales habilitados y diseño final del comprobante requieren validación con los datos reales del emisor.

### Puesta en marcha SAS

La homologación anterior del dueño no valida las credenciales de la SAS. Preparar y probar los dos ambientes de la SAS según [el instructivo vigente](FACTURACION-SAS.md).
