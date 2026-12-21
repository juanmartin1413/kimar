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
  assert.match(html, /Saldo neto: .*1\.?200,00/)
})

test('El PDF conserva los movimientos de varias páginas y el resumen final', () => {
  const ventas = Array.from({ length: 85 }, (_, i) => ({ ...estado.ventas[0], nroRemito: 'R-' + i }))
  const datos = prepararEstadoCuenta({ ...estado, ventas })
  assert.equal(datos.saldoTotal, 85250)
  const pdf = crearPdf(datos)
  assert.ok(pdf.getNumberOfPages() > 1)
  const contenido = pdf.output()
  assert.ok(contenido.startsWith('%PDF-'))
  assert.equal(contenido.match(/\(R-\d+\)/g).length, 85)
  assert.ok(contenido.indexOf('Saldo neto') > contenido.indexOf('(R-84)'))
  assert.match(contenido, /85\.200,00/)
})

test('Un cliente al día tiene un estado de cuenta de una página', () => {
  const pdf = crearPdf(prepararEstadoCuenta({ cliente: estado.cliente, ventas: [] }))
  assert.equal(pdf.getNumberOfPages(), 1)
  assert.ok(pdf.output().includes('Saldo neto'))
})
