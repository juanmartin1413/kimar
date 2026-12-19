export function opcionesNc(origen: string) {
  return [origen === 'libre'
    ? { value: 'anular_factura', label: 'Anular factura', description: 'Emite una NC por el total. No modifica cuenta corriente ni habilita una factura de reemplazo.' }
    : { value: 'anular_venta', label: 'Anular la venta', description: 'Los pagos registrados se conservan como saldo a favor. Revisá la deuda y la mercadería antes de anular la venta y solicitar la NC.' },
    { value: 'correccion_fiscal', label: 'Corregir y refacturar', description: origen === 'libre' ? 'Emite una NC por el total y habilita emitir una factura de reemplazo después de su autorización. El reemplazo no es automático.' : 'Conserva la venta y su deuda. Después de autorizarse la NC, permite emitir una factura de reemplazo en una acción separada.' }]
}
