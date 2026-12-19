import test from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'

async function load(path) {
  const source = await readFile(new URL(path, import.meta.url), 'utf8')
  const compiled = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ES2022 } }).outputText
  return import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
}
const { distribucionValida } = await load('../src/lib/cobranzas.ts')
const { saldoVenta, proximoVencimiento, saldoCliente } = await load('../src/lib/cuentaCorriente.ts')

test('una venta anulada no agrega deuda, crédito duplicado ni vencimientos', () => {
  const anulada = { clienteId: 'a', total: 100, creditoAplicado: 100, anuladaEn: '2026-12-18',
    cobranzas: [{ estado: 'cobrado', monto: 40 }, { estado: 'pendiente', monto: 60, fecha: '2026-12-20' }] }
  assert.equal(saldoVenta(anulada), 0)
  assert.equal(proximoVencimiento(anulada), undefined)
  assert.equal(saldoCliente([anulada, { clienteId: 'a', total: 25.25, cobranzas: [] }], 'a'), 25.25)
})

test('distribución editable admite exclusiones y centavos sin tolerar excesos', () => {
  assert.equal(distribucionValida([{ saldo: 100, aplicar: 100 }, { saldo: 200, aplicar: 200 }, { saldo: 300, aplicar: 50 }], 350), true)
  assert.equal(distribucionValida([{ saldo: 100, aplicar: 0 }, { saldo: 200, aplicar: 150 }], 150), true)
  assert.equal(distribucionValida([{ saldo: 1, aplicar: 0.1 }, { saldo: 1, aplicar: 0.2 }], 0.3), true)
  for (const aplicar of [-1, NaN, 100.001, 101]) assert.equal(distribucionValida([{ saldo: 100, aplicar }], aplicar), false)
  assert.equal(distribucionValida([{ saldo: 100, aplicar: 50 }], 100), false)
})

test('cuenta corriente descuenta imputaciones y créditos, no compromisos pendientes', () => {
  const venta = { total: 300, cobranzas: [{ estado: 'pendiente', monto: 250 }, { estado: 'cobrado', monto: 50 }] }
  assert.equal(saldoVenta(venta), 250)
  assert.equal(saldoVenta({ ...venta, creditoAplicado: 300 }), -50)
})

test('la carga de deuda incluye catálogo y las rutas de cobro conservan sus datos', async () => {
  const { resourcesForRoute } = await load('../src/lib/dataResources.ts')
  for (const rol of ['admin','gestor']) {
    const alta = resourcesForRoute('/interno/cobranzas/deuda', rol)
    for (const recurso of ['clientes','productos','cobranzas']) assert.ok(alta.includes(recurso))
    assert.ok(resourcesForRoute('/interno/cobranzas/nueva', rol).includes('ventas'))
  }
})

test('una transferencia grupal admite tres aplicaciones entre dos locales', () => {
  const filas = [
    { cliente: 'Honorio', saldo: 207200, aplicar: 207200 },
    { cliente: 'Directorio', saldo: 236800, aplicar: 236800 },
    { cliente: 'Honorio', saldo: 256500, aplicar: 56000 },
  ]
  assert.equal(distribucionValida(filas,500000), true)
  assert.equal(filas.reduce((s,d)=>s+d.saldo-d.aplicar,0),200500)
})
