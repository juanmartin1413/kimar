import test from 'node:test'
import assert from 'node:assert/strict'
import { resumenVentas } from '../src/lib/dashboardVentas.ts'

const productos = [{ id: 'a', nombre: 'Merluza', unidad: 'kg' }, { id: 'b', unidad: 'unidad' }]
const venta = fechaCreacion => ({
  fechaCreacion, total: 120, creditoAplicado: 20,
  items: [{ productoId: 'a', cantidad: 1.25 }, { productoId: 'b', cantidad: 4 }],
})

test('Diario usa la fecha argentina y cuenta cada venta una sola vez', () => {
  const r = resumenVentas([
    venta('2026-11-22T02:59:59Z'), venta('2026-11-22T03:00:00Z'),
    venta('2026-12-21'), venta('2026-12-22T02:59:59Z'), venta('2026-12-22T03:00:00Z'),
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
    const r = resumenVentas([venta(fin + 'T22:30:00-03:00'), venta('2026-12-21T21:30:00Z')], productos, periodo, '2026-12-21')
    assert.equal(r.chartData.length, 12)
    assert.equal(r.chartData.at(-2).total, 100)
    assert.equal(r.chartData.at(-1).total, 100)
    assert.equal(r.porProducto[0].kg, 2.5)
  }
})
