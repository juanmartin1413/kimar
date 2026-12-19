// Ejecutar desde la raíz de KIMAR con Node en la sesión del operador.
const fs = require('node:fs')
const path = require('node:path')
const { spawnSync } = require('node:child_process')

const script = fs.readFileSync(path.join(__dirname, 'RevisarCuentasExcel.sql'), 'utf8')
  .replace(/^--.*$/gm, '').replace(/\s+/g, ' ').trim()
if (!script.startsWith('WITH excel(') || script.slice(0,-1).includes(';')) throw Error('Revisar el SQL de consulta.')
const sql = "BEGIN READ ONLY; SET LOCAL statement_timeout='15s'; " + script + " ROLLBACK;"
const local = path.join(process.env.APPDATA || '', 'npm/node_modules/@railway/cli/bin/railway.exe')
const cli = fs.existsSync(local) ? local : 'railway'
const run = spawnSync(cli, ['ssh','--project','d39f4550-b28d-4e31-b43c-f75e22c8d436',
  '--environment','production','--service','Postgres','--','sh','-c',
  'psql -X -qAt -v ON_ERROR_STOP=1 -U "$PGUSER" -d "$PGDATABASE" -c "$1"', 'consulta', sql],
  { stdio:['inherit','pipe','inherit'], encoding:'utf8', timeout:180000, maxBuffer:8*1024*1024 })
if (run.error) throw run.error
if (run.status !== 0) throw Error('No se completó la consulta. Revisar la sesión de Railway.')
// json_agg de PostgreSQL puede separar sus elementos con saltos de línea.
const inicio = run.stdout.search(/\{\s*"exportado"\s*:/)
if (inicio < 0) throw Error('No llegó el resultado JSON. Podés usar RevisarCuentasExcel.sql desde tu cliente PostgreSQL.')
const fin = run.stdout.lastIndexOf('}')
let data
try {
  data = JSON.parse(run.stdout.slice(inicio, fin+1))
} catch {
  throw Error('La respuesta de Railway está incompleta o no es JSON válido. No se guardó ningún archivo.')
}
if (!data.exportado || !Array.isArray(data.fichas) || !Array.isArray(data.coincidencias)) throw Error('Resultado incompleto.')
const out = path.join(require('node:os').homedir(),'Downloads','kimar-revision-cuentas-' + Date.now() + '.json')
fs.writeFileSync(out,JSON.stringify(data,null,2),{flag:'wx'})
console.log('Archivo de revisión guardado en',out)
console.log('Fichas:', data.fichas.length, '· Coincidencias para revisar:', data.coincidencias.length)
