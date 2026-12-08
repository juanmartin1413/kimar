export function opcionesNc(origen: string) {
  return [origen === 'libre'
    ? { value: 'anular_factura', label: 'Anular factura', description: 'Emite una NC por el total. No modifica cuenta corriente ni habilita una factura de reemplazo.' }
    : { value: 'anular_venta', label: 'Anular la venta', description: 'Al autorizarse la NC, aplica crédito por el total de la venta y cancela sus compromisos de cobro. Los pagos registrados se conservan y pueden resultar en saldo a favor.' },
    { value: 'correccion_fiscal', label: 'Corregir y refacturar', description: origen === 'libre' ? 'Emite una NC por el total y habilita emitir una factura de reemplazo después de su autorización. El reemplazo no es automático.' : 'Conserva la venta y su deuda. Después de autorizarse la NC, permite emitir una factura de reemplazo en una acción separada.' }]
}
