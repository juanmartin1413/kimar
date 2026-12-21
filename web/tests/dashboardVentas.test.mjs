import test from 'node:test'
import assert from 'node:assert/strict'
import { resumenVentas } from '../src/lib/dashboardVentas.ts'

const productos = [{ id: 'a', nombre: 'Merluza', unidad: 'kg' }, { id: 'b', unidad: 'unidad' }]
const venta = fechaEntrega => ({
  fechaEntrega, fechaCreacion: "2026-12-21", total: 120, creditoAplicado: 20,
  items: [{ productoId: 'a', cantidad: 1.25 }, { productoId: 'b', cantidad: 4 }],
})

test('Seleccionar un día limita el detalle y conserva el gráfico y el total del rango', () => {
  const rango = { desde: '2026-12-18', hasta: '2026-12-20' }
  const ventas = [venta('2026-12-17'), venta('2026-12-18'), venta('2026-12-20'),
    { ...venta('2026-12-20'), total: 220 }, venta('2026-12-21')]
  const consultar = dia => resumenVentas(ventas, productos, 'diario', '2026-12-21', rango, dia)
  const r = consultar('2026-12-20')
  assert.deepEqual(r.chartData, consultar().chartData)
  assert.deepEqual(r.chartData.map(d => d.total), [100, 0, 300])
  assert.equal(r.totalPeriodo, 400)
  assert.equal(r.totalDetalle, 300)
  assert.equal(r.cantVentas, 2)
  assert.equal(r.ticketPromedio, 150)
  assert.equal(r.porProducto[0].kg, 2.5)
  const vacio = consultar('2026-12-19')
  assert.equal(vacio.totalDetalle, 0)
  assert.equal(vacio.ticketPromedio, 0)
  assert.equal(vacio.cantVentas, 0)
  assert.equal(vacio.totalKg, 0)
  assert.deepEqual(vacio.porProducto, [])
  assert.equal(consultar().totalDetalle, 400)
})

test('El rango recorta las semanas y los meses incluso al cambiar de año', () => {
  const rango = { desde: '2025-12-30', hasta: '2026-01-07' }
  const ventas = ['2025-12-29', '2025-12-30', '2025-12-31', '2026-01-01', '2026-01-07', '2026-01-08'].map(venta)
  for (const periodo of ['semanal', 'mensual']) {
    const r = resumenVentas(ventas, productos, periodo, '2026-12-21', rango)
    assert.deepEqual(r.chartData.map(d => d.inicio), ['2025-12-30', '2026-01-01'])
    assert.deepEqual(r.chartData.map(d => d.total), [200, 200])
    assert.equal(r.porProducto[0].kg, 5)
    const unico = resumenVentas(ventas, productos, periodo, '2026-12-21', { ...rango, hasta: rango.desde })
    assert.equal(unico.chartData.length, 1)
    assert.equal(unico.totalDetalle, 100)
  }
})

test('Diario usa la fecha de entrega y cuenta cada venta una sola vez', () => {
  const r = resumenVentas([
    venta('2026-11-21'), venta('2026-11-22'),
    venta('2026-12-21'), venta('2026-12-21'), venta('2026-12-22'),
    { ...venta('2026-12-21'), estadoComercial: 'anulada' },
  ], productos, 'diario', '2026-12-21')
  assert.equal(r.chartData.length, 30)
  assert.equal(r.chartData[0].total, 100)
  assert.equal(r.chartData.at(-1).total, 200)
  assert.equal(r.totalPeriodo, 300)
  assert.equal(r.cantVentas, 3)
  assert.equal(r.ticketPromedio, 100)
  assert.deepEqual(r.porProducto, [{ id: 'a', nombre: 'Merluza', kg: 3.75 }])
})

test('Semanal y mensual incluyen el último día de cada intervalo', () => {
  for (const [periodo, fin] of [['semanal', '2026-12-14'], ['mensual', '2026-11-30']]) {
    const r = resumenVentas([venta(fin), venta('2026-12-21')], productos, periodo, '2026-12-21')
    assert.equal(r.chartData.length, 12)
    assert.equal(r.chartData.at(-2).total, 100)
    assert.equal(r.chartData.at(-1).total, 100)
    assert.equal(r.porProducto[0].kg, 2.5)
  }
})

test('Ventas registradas juntas se separan por entrega y suman kilos de todos los productos', () => {
  const hoy = '2026-12-21'
  const rango = { desde: hoy, hasta: '2026-12-22' }
  const ventas = [venta(hoy), venta(rango.hasta)]
  ventas[0].items.push({ productoId: 'c', cantidad: 2.5 })
  const catalogo = [...productos, { id: 'c', nombre: 'Lenguado', unidad: 'kg' }]
  const consultar = dia => resumenVentas(ventas, catalogo, 'diario', hoy, rango, dia)
  assert.equal(consultar(hoy).cantVentas, 1)
  assert.equal(consultar(hoy).totalKg, 3.75)
  assert.equal(consultar(rango.hasta).totalKg, 1.25)
  assert.equal(consultar().totalKg, 5)
})
