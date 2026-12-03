# Facturación SAS en Railway

El único emisor es TESOROS MARINOS (SAS), CUIT 30-71971748-5. Los PDF mantienen el logo de KIMAR. La operación oficial comenzará con una base nueva, sin continuidad de las pruebas del dueño.

1. Preparar certificados y autorizaciones de la SAS para homologación y producción siguiendo [FACTURACION-SAS.md](FACTURACION-SAS.md).
2. Configurar exclusivamente `Facturacion__Emisores__sas__...` en el backend. `appsettings.json` incluye CUIT, razón social, domicilio, IIBB `CM 30-71971748-5 - Sede 901`, inicio de actividad `2026-10-01` (CM01 confirmado) y punto productivo 2. Configurar y verificar el punto de homologación. La habilitación de comprobantes A sigue pendiente (solicitud 1723023); no activar facturación real todavía.
3. Cargar certificado y clave privada PEM correspondientes a cada ambiente en variables secretas del backend. No reutilizar el par del dueño. Conservar saltos de línea y encabezados BEGIN/END. No cargar el CSR ni secretos en frontend/Git.
4. Retirar del despliegue las variables `Facturacion__Emisores__dueno__...` y `FACTURACION_EMISOR_ACTIVO`; ya no se usan. Mantener inicialmente `ARCA_ENVIRONMENT=homologation`.
5. Conservar variables de autenticación, CORS y almacenamiento. La creación de la base nueva y el cambio de conexión se coordinan expresamente: estos cambios de código no borran ni vacían bases.
6. Desplegar backend antes de web. La API aplica sus migraciones al arrancar. El volumen de archivos debe persistir entre despliegues.
7. En Configuración → Facturación ARCA, verificar la SAS y homologación. Probar factura y NC con datos válidos; verificar CAE, detalle y PDF de prueba. Una factura libre no modifica stock ni deuda; una venta sí, incluso en homologación.
8. Con el perfil productivo preparado, encender Facturación real, guardar modo y confirmar. El backend verifica credenciales y acceso mediante consultas sin emisión. La primera factura real debe respaldar una operación real.

El switch cambia solo el ambiente de la SAS. El ambiente guardado en base prevalece sobre ARCA_ENVIRONMENT y se conserva al reiniciar. No modifica solicitudes ya confirmadas ni convierte documentos de prueba en reales.

La validación anterior con credenciales del dueño no valida a la SAS. Este cambio no realizó emisiones reales ni modificó variables remotas de Railway.
