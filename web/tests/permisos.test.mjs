import test from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'

const source = await readFile(new URL('../src/lib/permisos.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ES2022 } }).outputText
const { rutaPermitida, homePorRol, canAnularVenta, canManageData, canGestionarClientes, canSeeComisiones, canVerPreparacion, canGestionarEntrega, canVerEntregas, canVerStock } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('encargado puede crear y editar clientes sin extender el permiso a vendedores', () => {
  for (const rol of ['admin', 'gestor', 'encargado', 'vendedor', 'deposito', 'repartidor']) {
    const permitido = ['admin', 'gestor', 'encargado'].includes(rol)
    assert.equal(canGestionarClientes(rol), permitido, rol)
    assert.equal(rutaPermitida(rol, '/interno/clientes/nuevo'), permitido, rol)
    assert.equal(rutaPermitida(rol, '/interno/clientes/123/editar'), permitido, rol)
  }
})

test('gestor y vendedor solo navegan por sus secciones, incluidos detalles', () => {
  const todas = ['dashboard', 'clientes', 'cuenta-corriente', 'pedidos', 'ventas', 'facturacion', 'cobranzas', 'productos', 'vendedores', 'comisiones', 'stock', 'preparacion', 'entregas', 'proveedores', 'compras', 'gastos', 'reportes', 'configuracion']
  for (const [rol, permitidas] of Object.entries({
    gestor: ['clientes', 'cuenta-corriente', 'ventas', 'facturacion', 'cobranzas', 'gastos'],
    vendedor: ['pedidos', 'ventas', 'cuenta-corriente', 'comisiones'],
    encargado: ['clientes', 'pedidos', 'ventas', 'cuenta-corriente', 'comisiones', 'preparacion', 'entregas'],
  })) {
    for (const seccion of todas) {
      assert.equal(rutaPermitida(rol, `/interno/${seccion}`), permitidas.includes(seccion), `${rol}: ${seccion}`)
      assert.equal(rutaPermitida(rol, `/interno/${seccion}/123`), permitidas.includes(seccion))
    }
    assert.equal(rutaPermitida(rol, homePorRol(rol)), true)
    assert.equal(rutaPermitida(rol, '/interno/ventas-privadas'), false)
  }
})

test('encargado opera preparación y entregas sin permisos administrativos', () => {
  for (const permiso of [canSeeComisiones, canVerPreparacion, canGestionarEntrega, canVerEntregas]) {
    assert.equal(permiso('encargado'), true)
  }
  assert.equal(canManageData('encargado'), false)
  assert.equal(canVerStock('encargado'), false)
  assert.equal(rutaPermitida('encargado', '/interno/ventas/nueva'), true)
  assert.equal(rutaPermitida('encargado', '/interno/ventas/nueva/'), true)
  assert.equal(canVerPreparacion('vendedor'), false)
  assert.equal(canVerEntregas('vendedor'), false)
})

test('vendedor consulta ventas pero no accede al alta', () => {
  assert.equal(rutaPermitida('vendedor', '/interno/ventas/nueva'), false)
  assert.equal(rutaPermitida('vendedor', '/interno/ventas/nueva/'), false)
  assert.equal(rutaPermitida('gestor', '/interno/ventas/nueva'), true)
  assert.equal(rutaPermitida('admin', '/interno/configuracion'), true)
  assert.equal(rutaPermitida('deposito', '/interno/stock'), true)
  assert.equal(rutaPermitida('repartidor', '/interno/ventas'), false)
})

test('anular ventas es un permiso independiente de administración', () => {
  for (const rol of ['admin','gestor','encargado']) assert.equal(canAnularVenta(rol), true)
  for (const rol of ['vendedor','deposito','repartidor']) assert.equal(canAnularVenta(rol), false)
  assert.equal(canManageData('encargado'), false)
})
