// Desde la raíz de KIMAR: node backend/scripts/RespaldoRailway.cjs
const fs = require('node:fs')
const path = require('node:path')
const os = require('node:os')
const crypto = require('node:crypto')
const { spawnSync } = require('node:child_process')
const project = 'd39f4550-b28d-4e31-b43c-f75e22c8d436'
const exe = path.join(process.env.APPDATA || '', 'npm/node_modules/@railway/cli/bin/railway.exe')
const cli = fs.existsSync(exe) ? exe : 'railway'
const soloArchivos = process.argv[2] === '--solo-archivos'
const dir = soloArchivos && process.argv[3] ? path.resolve(process.argv[3]) : path.join(os.homedir(), 'KimarBackups', new Date().toISOString().replace(/[:.]/g, '-'))
const remote = `set -eu
umask 077
f=$(mktemp /tmp/kimar.XXXXXXXX)
trap 'rm -f "$f"' EXIT
pg_dump -Fc --no-owner --no-privileges -U "$PGUSER" -d "$PGDATABASE" -f "$f"
pg_restore --file=/dev/null "$f"
echo KIMAR_BEGIN
sha256sum "$f"
base64 "$f"
echo KIMAR_END`

const volumen = remote.replace(/pg_dump[^]*?echo KIMAR_BEGIN/, 'tar -czf "$f" -C /app/wwwroot/uploads .\ntar -tzf "$f" >/dev/null\necho KIMAR_BEGIN')

function decode(raw, archivos = false) {
  const match = raw.replaceAll('\r','').match(/KIMAR_BEGIN\n([a-f0-9]{64})[^\n]*\n([a-zA-Z0-9+/=\n]+)\nKIMAR_END/)
  if (!match) throw Error('El envío del respaldo quedó incompleto.')
  const dump = Buffer.from(match[2], 'base64')
  const hash = crypto.createHash('sha256').update(dump).digest('hex')
  if (hash !== match[1] || (archivos ? dump.readUInt16BE(0) !== 0x1f8b : dump.subarray(0,5).toString() !== 'PGDMP')) throw Error('El archivo recibido no coincide con el respaldo.')
  return { hash, dump }
}

function run(args, capture = true) {
  const result = spawnSync(cli, args, { stdio: ['inherit', capture ? 'pipe' : 'inherit', 'inherit'],
    encoding: 'utf8', maxBuffer: 512 * 1024 * 1024 })
  if (result.error) throw result.error
  if (result.status !== 0) throw Error('Railway no completó la operación.')
  return result.stdout
}

if (require.main === module) {
  const estado = JSON.parse(run(['status','--json']))
  if (estado.id !== project || !estado.environments.edges.some(e => e.node.name === 'production')) throw Error('Revisá railway status. Se requiere el proyecto Kimar en production.')
  if (!soloArchivos) {
    console.log('Generando respaldo de PostgreSQL. Ingresá la frase SSH únicamente en tu terminal.')
    const { dump, hash } = decode(run(['ssh','--project',project,'--environment','production','--service','Postgres','--','sh','-c',remote.replaceAll('\n','; ')]))
    fs.mkdirSync(dir, { recursive:true, mode:0o700 })
    fs.writeFileSync(path.join(dir,'kimar.dump'), dump, { flag:'wx', mode:0o600 })
    fs.writeFileSync(path.join(dir,'kimar.dump.sha256'), hash + '  kimar.dump\n', { flag:'wx' })
    console.log('Base verificada con pg_restore y SHA-256 en', dir)
  }
  if (!process.argv.includes('--solo-db')) {
    fs.mkdirSync(dir, { recursive:true, mode:0o700 })
    console.log('Descargando PDF y adjuntos del backend. Ingresá la frase SSH únicamente en tu terminal.')
    const { dump, hash } = decode(run(['ssh','--project',project,'--environment','production','--service','backend','--','sh','-c',volumen.replaceAll('\n','; ')]), true)
    fs.writeFileSync(path.join(dir,'uploads.tar.gz'), dump, { flag:'wx', mode:0o600 })
    fs.writeFileSync(path.join(dir,'uploads.tar.gz.sha256'), hash + '  uploads.tar.gz\n', { flag:'wx' })
    console.log('Archivos verificados con tar y SHA-256 en', dir)
  }
}
module.exports = { remote, volumen, decode }
