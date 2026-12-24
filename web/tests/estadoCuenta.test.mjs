import test from 'node:test'
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
import { readFileSync } from 'node:fs'
import ts from 'typescript'

const require = createRequire(import.meta.url)
require.extensions['.ts'] = (mod, path) => {
  const { outputText } = ts.transpileModule(readFileSync(path, 'utf8'), {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  })
  mod._compile(outputText, path)
}
const { buildEstadoCuentaHTML, prepararEstadoCuenta } = require('../src/lib/estadoCuentaPdf.ts')
const { crearPdf } = require('../src/lib/descargarEstadoCuenta.ts')

const estado = {
  cliente: { nombre: 'Prueba & Asociados', calle: 'Córdoba' },
  ventas: [{
    fechaEntrega: '2026-12-15', items: [{ descripcion: 'Producto <especial>' }],
    total: 1500, estado: 'cobrado_parcial', cobranzas: [{ estado: 'cobrado', monto: 500 }],
  }],
  externas: [{ saldo: 250, datos: { fechaOperacion: '2026-12-14', vencimiento: '2026-12-21', total: 250, items: [] } }],
  saldoAFavor: 50, pendienteRecepcion: 100,
}

test('Ver presenta los movimientos y el saldo neto sin abrir impresión', () => {
  const html = buildEstadoCuentaHTML(estado)
  assert.doesNotMatch(html, /window\.print|<script/)
  assert.match(html, /Producto &lt;especial&gt;/)
  assert.match(html, /Deuda/)
  assert.match(html, /Saldo neto<\/small><b>.*1\.?200,00/)
})

test('El PDF conserva los movimientos de varias páginas y el resumen final', () => {
  const ventas = Array.from({ length: 85 }, (_, i) => ({ ...estado.ventas[0], nroRemito: 'R-' + i }))
  const datos = prepararEstadoCuenta({ ...estado, ventas })
  assert.equal(datos.saldoTotal, 85250)
  const pdf = crearPdf(datos)
  assert.ok(pdf.getNumberOfPages() > 1)
  const contenido = pdf.output()
  assert.ok(contenido.startsWith('%PDF-'))
  assert.equal(contenido.match(/\(Remito R-\d+\)/g).length, 85)
  assert.ok(contenido.indexOf('Saldo neto') > contenido.indexOf('(Remito R-84)'))
  assert.match(contenido, /85\.200,00/)
})

test('Un cliente al día tiene un estado de cuenta de una página', () => {
  const pdf = crearPdf(prepararEstadoCuenta({ cliente: estado.cliente, ventas: [] }))
  assert.equal(pdf.getNumberOfPages(), 1)
  assert.ok(pdf.output().includes('Saldo neto'))
})

test('Orden común, vencimientos, historial y desglose de pagos sin duplicar saldos', () => {
  const { movimientosCuenta, estadoMovimiento } = require('../src/lib/cuentaCorriente.ts')
  const venta = { ...estado.ventas[0], id: 'venta', nroRemito: '5045', total: 10000000, cobranzas: [
    { estado: 'pendiente', monto: 5000000, fecha: '2026-12-25' },
    { estado: 'cobrado', fecha: '2026-12-16', formaPago: 'transferencia', monto: 5000000 },
  ] }
  const libre = { ...estado.externas[0], id: 'fc', nroFactura: '00001-00000042', origen: 'libre', saldo: 100,
    datos: { ...estado.externas[0].datos, fechaOperacion: '2026-12-17',
      historicos: [{ fecha: '2026-12-17', formaPago: 'efectivo', monto: 50 }] },
    pagos: [{ fecha: '2026-12-18', formaPago: 'cheque', monto: 100 }] }
  const cuenta = { ...estado, ventas: [venta, { ...venta, id: 'anulada', anuladaEn: '2026-12-18' },
    { ...venta, id: 'pagada', total: 5000000 }], externas: [estado.externas[0], libre] }
  const lista = movimientosCuenta(cuenta.ventas, cuenta.externas)
  assert.deepEqual(lista.map(estadoMovimiento), ['Parcial','Anulada','Pagada','Parcial','Pendiente'])
  const datos = prepararEstadoCuenta(cuenta)
  assert.deepEqual(datos.filas.map(f => f.fecha), ['17/12/2026','15/12/2026','14/12/2026'])
  assert.equal(datos.filas[1].vence, '25/12/2026')
  assert.equal(datos.saldoTotal, 5000350)
  assert.match(datos.filas[0].pagos.map(p => p.texto).join(' '), /Efectivo.*Cheque/)
  assert.match(datos.filas[1].original, /10\.000\.000,00/)
  assert.match(datos.filas[1].pagos[0].importe, /- .*5\.000\.000,00/)
  assert.match(datos.filas[1].saldo, /5\.000\.000,00/)
  for (const doc of [crearPdf(datos).output(), buildEstadoCuentaHTML(cuenta)]) {
    assert.doesNotMatch(doc, /Factura libre|Venta por sistema|Manual|Pago histórico/i)
    assert.ok(doc.includes('Factura 00001-00000042') && doc.includes('Remito 5045'))
    assert.ok(doc.indexOf('Factura 00001-00000042') < doc.indexOf('Remito 5045'))
    assert.ok(doc.includes('Transferencia') && doc.includes('Cheque'))
  }
})

test('Un pago por línea aunque una sola operación ocupe varias páginas', () => {
  const pagos = Array.from({ length: 90 }, (_, i) => ({
    fecha: '2026-12-18', formaPago: 'medio-' + String(i).padStart(3, '0'), monto: 1,
  }))
  const externa = { ...estado.externas[0], pagos, saldo: 160, nroFactura: '00001-00000042' }
  const datos = prepararEstadoCuenta({ ...estado, ventas: [], externas: [externa] })
  assert.equal(datos.saldoTotal, 160)
  assert.equal(datos.filas.length, 1)
  const pdf = crearPdf(datos)
  assert.ok(pdf.getNumberOfPages() > 1)
  const output = pdf.output()
  assert.equal(output.match(/Medio-\d{3}/g).length, pagos.length)
  assert.ok(output.indexOf('Medio-089') < output.indexOf('Saldo neto'))
})
