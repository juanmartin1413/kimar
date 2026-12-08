import test from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'
async function moduleAt(file) {
  const source = await readFile(new URL('../src/lib/' + file, import.meta.url), 'utf8')
  const compiled = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ES2022 } }).outputText
  return import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
}
const { safeReturn } = await moduleAt('workNavigation.ts')
const { opcionesNc } = await moduleAt('notaCredito.ts')
const { resourcesForRoute } = await moduleAt('dataResources.ts')
const { rutaPermitida } = await moduleAt('permisos.ts')
test('el retorno conserva filtros y fragmentos y rechaza destinos externos o fuera del sistema', () => {
  const fallback = '/interno/clientes'
  assert.equal(safeReturn('/interno/clientes?buscar=Ana&vendedor=1#fila', fallback), '/interno/clientes?buscar=Ana&vendedor=1#fila')
  for (const invalid of [null, '', '//example.com', 'https://example.com', '/interno/../../acceso', '/interno/%2e%2e/acceso', '/interno/\\example.com', '/interno/clientes\n']) assert.equal(safeReturn(invalid, fallback), fallback)
})
test('las opciones de NC conservan los códigos del backend y distinguen venta de factura libre', () => {
  assert.deepEqual(opcionesNc('libre').map(o => o.value), ['anular_factura', 'correccion_fiscal'])
  assert.deepEqual(opcionesNc('venta').map(o => o.value), ['anular_venta', 'correccion_fiscal'])
  assert.match(opcionesNc('venta')[0].description, /pagos registrados se conservan/)
  assert.match(opcionesNc('venta')[1].description, /Conserva la venta y su deuda/)
  assert.match(opcionesNc('libre')[1].description, /no es automático/)
})
test('las páginas nuevas cargan sus recursos y mantienen las restricciones de roles', () => {
  for (const [path, expected] of [
    ['/interno/clientes/c1/editar', ['clientes', 'vendedores']],
    ['/interno/compras/nueva', ['compras', 'productos', 'proveedores', 'formasPagoProveedor']],
    ['/interno/cobranzas/nueva', ['cobranzas', 'clientes', 'ventas']],
    ['/interno/proveedores/p1/condiciones-pago/nueva', ['proveedores', 'formasPagoProveedor']],
    ['/interno/facturacion/f1/nota-credito', ['clientes']],
    ['/interno/trazabilidad/c1/comprobante/f1', ['clientes']],
  ]) {
    for (const resource of expected) assert.ok(resourcesForRoute(path, 'admin').includes(resource), path + ': ' + resource)
    for (const role of ['vendedor', 'deposito', 'repartidor']) assert.equal(rutaPermitida(role, path), false)
  }
  assert.equal(rutaPermitida('gestor', '/interno/facturacion/f1/nota-credito'), true)
  assert.equal(rutaPermitida('gestor', '/interno/compras/nueva'), false)
})
