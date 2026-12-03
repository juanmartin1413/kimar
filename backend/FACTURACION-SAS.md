# KIMAR SAS: alta en ARCA y cambio de ambiente

Guía revisada el 3 de diciembre de 2026. Único emisor: TESOROS MARINOS (SAS), CUIT 30-71971748-5; marca y logo: KIMAR. Se comienza con una base nueva. No se utiliza el perfil del dueño ni se migran sus comprobantes de prueba. La implementación no activa producción ni acredita que la SAS ya esté habilitada.

## 1. Representación y habilitación fiscal

Ingresar con la clave fiscal del representante autorizado y seleccionar **la CUIT de la SAS** como representado. Si no aparece, resolver primero la representación/delegación. SAS es la forma jurídica: verificar también su condición de responsable inscripta en IVA.

Datos verificados en el CM01 del trámite 25659614 (confirmado el 02/12/2026): CUIT 30-71971748-5, sede 901 (CABA), actividad 463130 con alta 01/10/2026 y jurisdicciones 901/902 desde 01/12/2026. La identificación de Convenio Multilateral es el CUIT más la jurisdicción sede; no se debe exigir un número antiguo ni usar el número de trámite aunque el campo «N.º de inscripción» esté vacío. Se imprime `CM 30-71971748-5 - Sede 901`. Fuente: [RG CA 3/2015, artículos 1, 2 y 4](https://www.boletinoficial.gob.ar/detalleAviso/primera/128763/20150728).

La solicitud de habilitación de comprobantes A 1723023 está pendiente al 03/12/2026. El punto de venta productivo 00002, KIMAR, ya fue dado de alta como RECE para aplicativo y web services. Los certificados de ambos ambientes se generaron fuera del repositorio y sus claves coinciden. Esto no acredita que estén cargados en Railway ni que la conexión de homologación haya sido validada.

Si es la primera solicitud de facturas A de la SAS, entrar a **Regímenes de Facturación y Registración (REAR/RECE/RFI) → Habilitación de Comprobantes**, completar el trámite de la sociedad (F. 856) y revisar el resultado. KIMAR implementa FC A y NC A comunes. Si la habilitación exige «Pago en CBU informada» u «Operación sujeta a retención», hay que ampliar el módulo antes de activar producción. [Solicitud oficial](https://www.arca.gob.ar/facturacion/regimen-general/solicitud.asp), [clases de comprobantes](https://www.arca.gob.ar/facturacion/regimen-general/comprobantes.asp).

## 2. Punto de venta

En **Administración de Puntos de Venta y Domicilios**, elegir la SAS y crear un punto para **Factura Electrónica - RI IVA - Aplicativo y Webservices** (en interfaces anteriores: RECE para aplicativo y web services). Asociar el domicilio correspondiente y anotar el número. Usar un punto dedicado al sistema, distinto del de Comprobantes en Línea. No asumir que es el número 1 ni reutilizar el perfil del dueño. [Tipos oficiales](https://www.afip.gob.ar/facturacion/documentos/puntos-de-venta.pdf), [modalidades](https://www.afip.gov.ar/facturacion/regimen-general/modalidades.asp).

## 3. Certificado de producción

El responsable técnico genera clave y CSR de la SAS fuera del repositorio, reemplazando los datos de ejemplo:

```text
openssl genrsa -out kimarsas-prod.key 2048
openssl req -new -key kimarsas-prod.key -subj "/C=AR/O=RAZON_SOCIAL_SAS/CN=kimarsasprod/serialNumber=CUIT CUIT_SAS_SIN_GUIONES" -out kimarsas-prod.csr
```

En **Administración de Certificados Digitales**, seleccionar la SAS, **Agregar Alias** (`kimarsasprod`), cargar el `.csr` y descargar el `.crt`. Conservar su clave privada correspondiente. El backend usa certificado y clave PEM; no necesita PFX. No enviar la clave privada por chat ni subirla como CSR. [Instructivo oficial](https://www.arca.gob.ar/ws/WSAA/WSAA.ObtenerCertificado.pdf).

## 4. Autorizar el servicio

En **Administrador de Relaciones de Clave Fiscal → Nueva Relación**:

1. Representado: SAS.
2. Servicio: **Webservices → Facturación Electrónica**, correspondiente a `wsfe`/WSFEv1.
3. Representante: computador fiscal propio del alias `kimarsasprod`.
4. Revisar CUIT, servicio y alias; confirmar.

El sistema usa integración propia; no requiere delegar a un proveedor externo. El certificado solo no autoriza el servicio. [Procedimiento oficial](https://www.afip.gob.ar/ws/WSAA/ADMINREL.DelegarWS.pdf).

## 5. Homologación

Para pruebas, habilitar **WSASS** desde la cuenta de una persona humana autorizada. Crear certificado y alias de homologación, y autorizar `wsfe` para la CUIT representada de pruebas de la SAS. Configurar su punto de venta de homologación. Los certificados de pruebas y producción son independientes. [Certificados por ambiente](https://www.arca.gob.ar/ws/documentacion/certificados.asp), [manual WSASS](https://www.arca.gob.ar/ws/WSASS/html/index.html).

## 6. Variables del backend

Usar exclusivamente `Facturacion__Emisores__sas__...`. Retirar del despliegue las antiguas variables del dueño y `FACTURACION_EMISOR_ACTIVO`. CUIT, razón social y domicilio del PDF ya están en `appsettings.json`; los restantes datos deben completarse:

```dotenv
Facturacion__Emisores__sas__Cuit=30719717485
Facturacion__Emisores__sas__RazonSocial=TESOROS MARINOS
Facturacion__Emisores__sas__Domicilio=Miller 2232, piso 1, departamento D, CABA, CP 1431
Facturacion__Emisores__sas__IngresosBrutos=CM 30-71971748-5 - Sede 901
Facturacion__Emisores__sas__InicioActividades=2026-10-01
Facturacion__Emisores__sas__homologation__PuntoVenta=PUNTO_PRUEBAS
Facturacion__Emisores__sas__production__PuntoVenta=2
```

Cargar pares independientes de variables secretas, con contenido PEM completo:

| Ambiente | Certificado | Clave privada |
| --- | --- | --- |
| Pruebas | `Facturacion__Emisores__sas__homologation__CertificadoPem` | `Facturacion__Emisores__sas__homologation__ClavePrivadaPem` |
| Real | `Facturacion__Emisores__sas__production__CertificadoPem` | `Facturacion__Emisores__sas__production__ClavePrivadaPem` |

Conservar saltos de línea y encabezados BEGIN/END. El CSR no es el certificado. Los secretos no van en frontend ni Git. Reiniciar/desplegar backend después de cargar variables.

## 7. Activación en Configuración

Desplegar backend con migración `AddConfiguracionFiscal` antes del frontend. La migración no cambia el emisor ni activa producción.

Como administrador, ir a **Configuración → Facturación ARCA**. No hay selector de emisor: siempre es la SAS. El switch apagado corresponde a **Homologación** y encendido a **Producción**. Cambiarlo y usar **Guardar modo**. Verificar CUIT y punto de venta. Completar una FC A y NC A de la SAS en homologación antes de activar producción. Las facturas libres permiten probar sin deuda ni stock; las ventas de prueba sí producen efectos internos.

Cuando ARCA y el perfil real estén preparados, encender el switch, guardar y confirmar los datos del emisor y su habilitación para A común. La primera emisión productiva debe corresponder a una operación real.

Al guardar, el backend verifica certificado, clave y vigencia; autentica y consulta la última FC A y NC A. No emite comprobantes para probar. La consulta verifica acceso, pero no reemplaza comprobar el alta del punto de venta y la habilitación fiscal. Ante error, conserva la selección anterior.

El ambiente persiste en base de datos para todas las instancias y reinicios, con historial de usuario, fecha y cambio. Antes del primer guardado, se usa `ARCA_ENVIRONMENT` (homologation por defecto); después prevalece la base. La variable antigua de emisor se ignora. Una pantalla desactualizada debe recargarse antes de guardar.

Dentro del circuito de la SAS, el switch afecta nuevas solicitudes. Las solicitudes confirmadas, NC y reemplazos mantienen su ambiente para evitar cruzar pruebas con producción. Los borradores preparados para otro ambiente requieren revisión. Esto no implica soporte ni migración de comprobantes del dueño.

API administrativa: `GET/PUT /api/configuracion/facturacion`, solo admin. El PUT recibe ambiente, versión leída, CUIT y punto confirmados y aceptación de producción. No admite elegir emisor. El GET muestra únicamente los dos ambientes de la SAS, sin secretos.
