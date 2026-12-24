# Deploy KIMAR API en Railway

## Pasos

### 1. Crear servicio PostgreSQL en Railway
- En tu proyecto Railway → "Add Service" → "Database" → "PostgreSQL"
- Railway provee la variable `DATABASE_URL` automáticamente

### 2. Crear servicio para la API
- "Add Service" → "GitHub Repo"
- Seleccionar el repo, configurar **Root Directory**: `backend/KimarApi`
- Railway detecta el Dockerfile automáticamente

### 3. Variables de entorno del servicio `kimar-api`
Configurar en Railway → Service → Variables:

| Variable | Valor |
|----------|-------|
| `DATABASE_URL` | `${{kimar-db.DATABASE_URL}}` (referencia al servicio DB) |
| `JWT_SECRET` | Generar 64 chars aleatorios (Railway → Generate) |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `AllowedOrigins__0` | `https://kimarcompany.com.ar` |
| `AllowedOrigins__1` | `https://www.kimarcompany.com.ar` |

### 4. Primer deploy
Al arrancar, la API:
1. Ejecuta `db.Database.Migrate()` → aplica la migración inicial
2. Ejecuta `SeedData.InitializeAsync()` → carga datos iniciales (si la DB está vacía)

La cartera inicial vigente es la planilla de 63 clientes del 26/11/2026, incluida
en `Data/Seed/clientes-2026-11-26.json`: Luciano 27, Marcos 24 y Manolo 12.
Incluye calle, altura y código postal separados. Los datos vacíos o `-` se
guardan como nulos; no se completan domicilios ni códigos postales por inferencia.

Para reiniciar el entorno de prueba con esta cartera, desplegar primero la versión
que contiene este seed y la migración `AddCodigoPostalCliente`, detener la API,
recrear la base de pruebas y reiniciar la API con `DATABASE_URL` apuntando a la
base nueva. El seed no reemplaza clientes en bases ya pobladas. La recreación
elimina los datos anteriores y vuelve a cargar también usuarios, productos y
proveedores iniciales.

### 5. Verificar
- `GET https://tu-api.railway.app/health` → `{"status":"ok"}`
- `GET https://tu-api.railway.app/swagger` → Swagger UI
- `POST /auth/login` con `{"email":"marcos.monclus@kimarcompany.com.ar","password":"kimar123"}`

### Verificación de deudas anteriores al 19/12/2026

Antes del despliegue, verificar el respaldo recuperable de la base y de los archivos como indica [Facturación en Railway](FACTURACION-RAILWAY.md). Al iniciar una versión que incluya `20261219160000_ImportarDeudasDiciembre`, EF aplica una sola vez la [planilla consolidada](KimarApi/Data/Seed/deudas-2026-12-19.sql) sobre la cartera existente. No hace falta correr el script manual de Pescadorita. Una base nueva sin clientes queda sin deudas.

El máximo es de 30 operaciones por $26.863.455. Las coincidencias por factura externa o por cliente, fecha e importe original se omiten. Revisar también los avisos de fichas ambiguas o inactivas y de posibles coincidencias con facturas libres. Una fila omitida requiere conciliación individual, ya que reiniciar la API no repite la migración.

Esta consulta de solo lectura muestra los importes que agregó la migración, incluso si después se registraron pagos. Excluye operaciones previas, incluidas las del script manual. Las revisiones automáticas usan el UUID vacío como identificador de sistema.

```sql
SELECT c."Nombre", count(*) AS nuevas,
       sum((r."Datos"::jsonb ->> 'total')::numeric) AS importe_inicial,
       array_agg(r."Datos"::jsonb ->> 'fechaOperacion' ORDER BY r."Datos"::jsonb ->> 'fechaOperacion') AS fechas
FROM "RevisionesDeuda" r
JOIN "Cobranzas" d ON d."Id" = r."CobranzaId"
JOIN "Clientes" c ON c."Id" = d."ClienteId"
WHERE r."Datos"::jsonb ->> 'fuente' = '20261219160000_ImportarDeudasDiciembre'
GROUP BY c."Id", c."Nombre"
ORDER BY c."Nombre";
```

### Contraseñas iniciales
Todos los usuarios tienen contraseña `Lango2026*`. Cambiarlas después del primer login.

### Volumen para adjuntos
Las fotos (comprobantes de compras y remitos firmados de entregas) se guardan en disco en `Storage:UploadsPath` (`wwwroot/uploads` → `/app/wwwroot/uploads` en el contenedor). El servicio de la API necesita un **Volume** de Railway montado en `/app/wwwroot/uploads`; sin él, los archivos se pierden en cada deploy.

### Usuarios operativos

El rol `encargado` combina Pedidos, Ventas, Cuenta Corriente y sus propias
liquidaciones con Pedidos a preparar y Pedidos a entregar. Puede consultar todas
las carteras y cargar/editar pedidos pendientes para cualquier cliente, conservando
el vendedor comercial. Puede anular cualquier venta, revisar la constancia y resolver devoluciones o pérdidas.
La anulación mantiene los efectos sobre pagos, stock, comisiones y notas de crédito.
No concede acceso general a Facturación, Cobranzas, Stock ni Administración.
Los vendedores pueden descargar remitos y facturas de las cuentas de su cartera,
incluidas las facturas libres vinculadas y ventas de otros vendedores.

La migración `20261212120000_ManuelEncargado` asigna este rol al usuario
`manuel.gonzalez@kimarcompany.com.ar` en bases existentes. El seed también lo crea
con ese rol en bases nuevas. Conserva su registro de vendedor Manolo, clientes,
comisiones e historial. Se aplica al iniciar la API actualizada; Manuel debe cerrar
sesión y volver a ingresar para renovar el rol guardado en su sesión.

El módulo web Vendedores fue retirado. La URL anterior redirige a Clientes, donde
se mantiene la asignación de cartera. Las entidades y la API de vendedores siguen
disponibles para integraciones y altas por script.
Al arrancar, además del seed inicial, la API garantiza (idempotente) que existan `deposito@kimarcompany.com.ar` (Depósito) y `david@kimarcompany.com.ar` (David, Repartidor) con la contraseña inicial. Si la base ya tiene al repartidor con el email anterior (`repartidor1@kimarcompany.com.ar`), el seed lo renombra en lugar de crear uno nuevo.

### CORS
Configurar ambos dominios del frontend (`AllowedOrigins__0` y `AllowedOrigins__1`) en el servicio de la API. Los valores de entorno de Railway tienen prioridad sobre `appsettings.json`.
