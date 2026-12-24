# Especificación de Módulos del Sistema Interno

## Actualización: Encargado (12/12/2026)

El encargado ve Pedidos, Ventas y Cuenta Corriente de todos los vendedores, sus
propias liquidaciones de comisiones, Pedidos a preparar y Pedidos a entregar.
Puede cargar y editar pedidos pendientes para clientes de cualquier cartera y
operar preparación, asignación de reparto y documentación de entregas. Cargar un
pedido no cambia el vendedor del cliente ni atribuye su comisión al encargado.
Puede registrar ventas y anular cualquier venta, consultar la constancia y resolver
devoluciones o pérdidas. La anulación conserva los ajustes de stock, pagos y comisiones
y genera la nota de crédito cuando corresponde. No concede permisos generales
de administración o facturación. Manuel Gonzalez (Manolo) recibe este rol conservando su cartera
y su historial. No se agrega acceso al módulo Stock.

El módulo Vendedores se retira de la interfaz; su URL redirige a Clientes.
La asignación de vendedores continúa desde Clientes y las altas de vendedores se
realizan por script. Se conservan las entidades comerciales y sus relaciones.

Las secciones siguientes describen la especificación inicial del sistema.

## Visibilidad por Rol

| Módulo | Admin | Gestor | Vendedor |
|--------|-------|--------|----------|
| Dashboard | ✅ (completo) | ❌ | ❌ |
| Clientes | ✅ | ✅ | ✅ (solo lectura) |
| Cuenta Corriente | ✅ | ✅ | ✅ (su cartera) |
| Pedidos | ✅ | ✅ | ✅ (solo los suyos) |
| Ventas | ✅ | ✅ | ❌ |
| Cobranzas | ✅ | ✅ | ❌ |
| Productos & Precios | ✅ | ✅ | ✅ (solo lectura) |
| Stock | ✅ | ✅ | ❌ |
| Proveedores | ✅ | ✅ | ❌ |
| Gastos Fijos | ✅ | ✅ | ❌ |
| Vendedores | ✅ | ✅ | ❌ |
| Reportes | ✅ | ❌ | ❌ |
| Configuración | ✅ | ❌ | ❌ |

## Módulo 1: Dashboard
**Acceso**: Solo Admin

Secciones:
- **KPIs principales**: Deuda total por cobrar, Cobros del día, Cobranzas vencidas
- **Resumen por vendedor**: Total adeudado por cada cartera (Marcos / Lucho / Lucas)
- **Alertas**: Ventas vencidas sin cobrar, Stock bajo (futuro)
- **Últimas ventas registradas**

## Módulo 2: Clientes
**Acceso**: Admin (completo), Gestor (completo), Vendedor (solo lectura)

Funcionalidades:
- Listado con búsqueda por nombre
- Filtro por vendedor asignado
- Alta de nuevo cliente (nombre, dirección, teléfonos, email, vendedor)
- Edición y baja lógica (activo/inactivo)
- Ficha de cliente: datos + historial de ventas/deuda

Campos de dirección (Argentina):
- Calle, Altura, Localidad, Provincia (default: Buenos Aires)

Teléfonos:
- Almacenados como texto libre para flexibilidad
- Placeholder sugiere formato: 011 15-XXXX-XXXX

## Módulo 3: Cuenta Corriente

Admin, gestor y encargado consultan todas las carteras. El vendedor consulta
a sus clientes asignados, incluso las ventas de otros vendedores. Pueden descargar
remitos y facturas disponibles, incluidas las facturas libres vinculadas.

La pantalla mezcla deudas manuales, facturas libres y ventas por sistema por fecha
de operación descendente. Incluye saldadas y anuladas. La vista previa y el PDF
solo incluyen pendientes y detallan el importe original, los pagos aplicados
y el saldo restante de las operaciones parciales.

Recepción de pagos admite hasta 10 imágenes o PDF de hasta 8 MB cada uno.
Solo se comprimen imágenes. La cámara sigue siendo exclusiva para fotos.

## Módulo 4: Pedidos
**Acceso**: Admin, Gestor, Vendedor

Flujo:
1. Seleccionar cliente
2. Agregar ítems: producto, cantidad (kg), precio (pre-completado desde lista, editable)
3. Agregar observaciones
4. Guardar como Pedido (estado: "pendiente")

Admin/Gestor pueden convertir un Pedido en Venta.

## Módulo 5: Ventas
**Acceso**: Admin, Gestor

Acciones:
- Ver listado de ventas (con filtros: cliente, vendedor, estado, fecha)
- Convertir Pedido en Venta (ajustar precios/cantidades, ingresar N° Remito y Factura)
- Registrar plan de cobro al crear la Venta (1 o más Cobranzas)
- Ver detalle de venta con estado de cobranzas

## Módulo 6: Cobranzas
**Acceso**: Admin, Gestor

Funcionalidades:
- Agenda: vista de cobranzas pendientes ordenadas por fecha de vencimiento
- Registrar cobro efectivo: fecha real, monto, forma de pago
- Asociar opcionalmente a una Venta
- Al cobrar: actualiza estado de la Venta (DEBE → COBRADO PARCIAL → PAGADO)
- Filtros: por fecha, por vendedor, por estado, por cliente

## Módulo 7: Productos & Precios
**Acceso**: Admin (completo), Gestor (completo), Vendedor (solo lectura)

Funcionalidades:
- Listado de productos con precio actual
- Edición rápida de precio (celda editable inline)
- Alta de nuevo producto con categoría
- Baja lógica (activo/inactivo)
- Categorías: Calamares, Langostinos, Bivalvos, Pescados, Pulpos, Otros

## Módulo 8: Stock
**Acceso**: Admin, Gestor

Funcionalidades:
- Inventario actual: producto, stock en kg, precio de lista
- Registrar entrada (compra a proveedor): producto, cantidad, proveedor, fecha
- Registrar salida manual (ajuste, merma)
- Las ventas confirmaras descuentan stock automáticamente (futuro)
- Alerta visual cuando stock < umbral configurable

## Módulo 9: Proveedores
**Acceso**: Admin, Gestor

Funcionalidades:
- ABM de proveedores (nombre, CUIT, teléfono, email, contacto)
- Registro de deudas a proveedores (concepto, monto, vencimiento)
- Estado de cada deuda: DEBE / PAGADO
- Total adeudado a proveedores

## Módulo 10: Gastos Fijos
**Acceso**: Admin, Gestor

Funcionalidades:
- Registro mensual de gastos fijos por categoría
- Categorías: Alquiler, Servicios, Sueldos, Transporte, Otros
- Marcar como pagado/pendiente
- Resumen mensual: total de gastos del mes

## Módulo 11: Vendedores
**Acceso**: Admin, Gestor

Funcionalidades:
- ABM de vendedores
- Asignación de clientes a cada vendedor
- Vista de cartera: clientes asignados + deuda total de la cartera

## Módulo 12: Reportes
**Acceso**: Solo Admin

Reportes disponibles:
- Deuda total por cobrar (agrupada por vendedor)
- Clientes con deuda vencida (más de X días)
- Cobranzas del período (día / semana / mes)
- Ventas del período
- Total de gastos del mes

## Módulo 13: Configuración
**Acceso**: Solo Admin

Funcionalidades:
- Listado de usuarios del sistema
- Crear nuevo usuario (nombre, email, rol, contraseña)
- Cambiar contraseña de cualquier usuario
- Activar/desactivar usuarios
## Recepción de pagos

El módulo permite a admin, gestor, vendedor y encargado registrar recepciones vinculadas al usuario autenticado. Vendedores eligen clientes de su cartera; encargado y gestión pueden elegir cualquier cliente. Vendedor y encargado consultan sus propias recepciones; administración consulta todas.

Las recepciones pendientes no afectan deuda ni comisiones. Admin/gestor confirma individualmente el ingreso, incluso propio, sin distribuir. La distribución se realiza después desde Cobranzas. Administración o el propio receptor pueden anular recepciones todavía no confirmadas, con motivo. Confirmadas y anuladas permanecen en historial; no se editan ni eliminan.

La constancia RP tiene numeración única, datos originales y PDF con marca Kimar. Solo el receptor puede descargarla o compartirla. Las fotos se guardan junto a la recepción en PostgreSQL para garantizar atomicidad del alta y evitar archivos huérfanos; tienen acceso autenticado y límite de 8 MB. Esto difiere del almacenamiento en disco utilizado por otros adjuntos.

Cobranzas permite aplicar anticipos manualmente. Las aplicaciones tienen identidad de operación, usuario y fecha; no generan otro ingreso. Los indicadores de caja usan pagos completos por fecha de ingreso y las comisiones usan fecha de aplicación. Las recepciones y aplicaciones aparecen en Trazabilidad.

Migraciones: RecepcionPagos y AplicacionesSaldoCliente. Se conservan fechas históricas cuando no existe fecha explícita de ingreso/aplicación. Las pruebas de integración requieren KIMAR_TEST_DB apuntando a PostgreSQL aislado; cada fixture crea su propia base.

Recepción de pagos: admite hasta 10 fotos (8 MB por imagen), con eliminación individual antes de guardar y selectores de cámara/galería con el estilo de entregas. La hora de recepción se carga en horario argentino y aparece en listado, detalle y PDF. La hora de registros anteriores queda sin especificar; sus fotos siguen accesibles. Migración: RecepcionMultiplesArchivosYHora.

Actualización del circuito de recepción: los estados visibles son Recibido, Confirmado y Anulado (el valor interno pendiente representa Recibido). El receptor puede anular sus propios recibidos con motivo; gestión puede anular cualquier recibido. Confirmar ingreso nunca distribuye: crea un único pago disponible. Cobranzas muestra Pagos a distribuir y abre el formulario de Nueva cobranza precargado en modo distribución de un pago existente, sin volver a registrar el ingreso. No hay actualización periódica ni por foco; Buscar aplica filtros y Actualizar recarga manualmente. Descargar y Compartir están disponibles para el receptor en filas y detalle. Compartir prepara el PDF para el selector del teléfono; en equipos sin soporte descarga e indica adjuntarlo manualmente por WhatsApp.

Administración (admin/gestor) puede descargar y compartir las constancias de todas las recepciones, conservando los datos del receptor original. Vendedor y encargado solo acceden a las propias. Acciones agrupadas y uniformes en tabla de escritorio, tarjetas para pantallas pequeñas y panel superior del detalle.

Constancia de recepción orientada al cliente: importe destacado, cliente, receptor, medio y una única fecha/hora aproximada de recepción. No expone observaciones, fecha de carga ni confirmación administrativa. Las anuladas muestran advertencia de invalidez; registros sin hora conservan esa ausencia. Aclaración a ancho completo con ajuste por métricas Helvetica, consistente con los comprobantes fiscales.

## Deudas externas y grupos de cobranza

Desde Cobranzas, administración y gestión pueden usar **Nueva deuda** para registrar operaciones externas. El importe original incluye lo ya pagado. Cada pago histórico descuenta saldo y conserva su fecha y medio en la operación. No genera ingresos, cheques en cartera ni comisiones. Si el dinero ya figura en **Pagos a distribuir**, aplicarlo desde allí sin repetirlo como histórico. Para dinero nuevo usar **Ingresar cobro**.

En **Deudas externas** se consultan también las operaciones saldadas. Corregir una carga manual requiere un motivo y queda registrado en Trazabilidad. Una deuda con cobros posteriores o vinculada a facturación no admite esa edición.

En Facturación, **Generar deuda** permite crearla desde una factura libre autorizada en producción o vincular una carga manual del mismo cliente e importe. Una corrección fiscal conserva la deuda comercial y los pagos. La anulación comercial mediante NC autorizada cancela la deuda y libera los cobros efectivos para su titular original.

En Cuenta Corriente, **Grupos de cobranza** reúne locales que mantienen cuentas individuales. Cada cliente puede integrar un grupo a la vez. La selección de grupo en Recepción de pagos e Ingresar cobro permite distribuir un único ingreso entre los locales actuales. Revisar la propuesta por vencimiento antes de confirmar. Los excedentes del grupo quedan a su favor. Cambiar integrantes conserva las aplicaciones anteriores.

Para conciliar la carga inicial, comparar por cliente los totales y pagos de cada operación con su planilla. Verificar el saldo neto una vez descontados los anticipos disponibles. No volver a cargar operaciones que ya figuren en ventas o en deudas externas.
