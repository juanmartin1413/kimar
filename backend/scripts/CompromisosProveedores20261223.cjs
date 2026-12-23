// PowerShell desde la raiz de KIMAR. Sin argumentos muestra la simulacion.
// node .\backend\scripts\CompromisosProveedores20261223.cjs
// Para guardar, repetir con --aplicar luego de revisar el detalle.
const fs = require('node:fs')
const path = require('node:path')
const { spawnSync } = require('node:child_process')
const { homedir } = require('node:os')
const { createHash } = require('node:crypto')

const args = process.argv.slice(2)
if (args.length > 1 || (args.length && !['--aplicar', '--sql'].includes(args[0]))) {
  throw Error('Opciones permitidas: --sql (imprime simulación) o --aplicar (guarda en producción).')
}
const aplicar = args[0] === '--aplicar'
// Los datos comerciales quedan fuera del repositorio. La huella fija las filas aprobadas.
const archivo = path.join(homedir(), 'KimarBackups', 'Importaciones', 'CompromisosProveedores20261223.json')
const filas = JSON.parse(fs.readFileSync(archivo, 'utf8'))
const json = JSON.stringify(filas)
if (createHash('sha256').update(json).digest('hex') !== '627c4a7ef84ab8d98bbc971ff400cbc7ffc584688a0924b514e2d98f5345322d') {
  throw Error('El archivo no coincide con el lote revisado. No se procesó la carga.')
}
const total = filas.reduce((s, f) => s + f.monto, 0)
const sql = fs.readFileSync(path.join(__dirname, 'CompromisosProveedores20261223.sql'), 'utf8').trim()
  .replace('__LOTE__', Buffer.from(json).toString('base64')).replaceAll('__TOTAL__', String(total))
if (!sql.endsWith('ROLLBACK;')) throw Error('Falta el cierre de la simulación.')
if (args[0] === '--sql') {
  console.log(sql)
  process.exit(0)
}
if (aplicar) {
  console.table(filas)
  console.log('Importe del lote en pesos, incluidos los vencidos', total.toLocaleString('es-AR'))
  console.log('Revisá los proveedores y los medios de pago. Para guardar escribí CONFIRMAR y presioná Enter.')
  const respuesta = Buffer.alloc(64)
  const n = fs.readSync(0, respuesta, 0, respuesta.length, null)
  if (respuesta.toString('utf8', 0, n).trim() !== 'CONFIRMAR') {
    console.log('Cancelado antes de conectar a Railway.')
    process.exit(1)
  }
}
const verificar = `SELECT 'KIMAR_OK', count(*), sum("Monto"), count(*) FILTER (WHERE "Estado"='pendiente'),
  count(*) FILTER (WHERE "FormaPago"='echeq'), sum("Monto") FILTER (WHERE "FormaPago"='echeq')
  FROM "CuotasProveedor" WHERE "Id" IN (
    SELECT ('f75883d4-9e21-4b14-83db-20261223' || lpad(i::text,4,'0'))::uuid FROM generate_series(1,13) i
  );`
const command = aplicar ? sql + ' ' + sql.replace(/ROLLBACK;$/, 'COMMIT;') + ' ' + verificar : sql
const exe = path.join(process.env.APPDATA || '', 'npm/node_modules/@railway/cli/bin/railway.exe')
console.log(aplicar ? 'KIMAR · Guardando compromisos en producción' : 'KIMAR · Simulación sin guardar cambios')
const result = spawnSync(fs.existsSync(exe) ? exe : 'railway', [
  'ssh', '--project', 'd39f4550-b28d-4e31-b43c-f75e22c8d436',
  '--environment', 'production', '--service', 'Postgres', '--', 'sh', '-c',
  'psql -X -At -v ON_ERROR_STOP=1 -P pager=off -U "$PGUSER" -d "$PGDATABASE" -c "$1"',
  'compromisos', command.replace(/\s+/g, ' ')
], { stdio: ['inherit', 'pipe', 'inherit'], encoding: 'utf8' })
console.log(result.stdout || '')
if (result.error) throw result.error
if (result.status !== 0) {
  console.error('Sin confirmación. Revisá el error y ejecutá la simulación antes de reintentar.')
  process.exit(1)
}
if (aplicar && !result.stdout.includes('KIMAR_OK|13|' + total + '.00|')) {
  throw Error('No se pudo verificar el resultado posterior al COMMIT. Revisá la cuenta antes de reintentar.')
}
console.log(aplicar ? 'Carga confirmada.' : 'Simulación finalizada. No se guardaron cambios.')
