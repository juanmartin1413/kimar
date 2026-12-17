'use client'

import { ItemVenta } from '@/lib/types'
import { ComprobanteFiscal, condicionIvaLabels, conceptoLabels, fechaFiscal, unidadesFactura, DatosFactura, ReceptorFiscal } from '@/lib/facturacion'
import { formatPesoFiscal } from '@/lib/format'

const field = 'w-full rounded-lg border border-gray-300 px-3 py-2 text-sm bg-white'
export function ReceptorFields({ value, onChange, disabled = false, required = false }: { value: ReceptorFiscal; onChange: (r: ReceptorFiscal) => void; disabled?: boolean; required?: boolean }) {
  return <fieldset disabled={disabled} className="grid gap-3 sm:grid-cols-2">
    <label className="text-sm">Razón social<input required={required} className={field} value={value.razonSocial} maxLength={200} onChange={e => onChange({ ...value, razonSocial: e.target.value })} /></label>
    <label className="text-sm">CUIT<input required={required} className={field} value={value.cuit} onChange={e => onChange({ ...value, cuit: e.target.value })} /></label>
    <label className="text-sm">Condición IVA<select required={required} className={field} value={value.condicionIva || ''} onChange={e => onChange({ ...value, condicionIva: Number(e.target.value) })}>
      <option value="">Seleccionar…</option>{Object.entries(condicionIvaLabels).map(([id, name]) => <option key={id} value={id}>{name}</option>)}
    </select></label>
    <label className="text-sm">Domicilio fiscal<input required={required} className={field} value={value.domicilio} maxLength={300} onChange={e => onChange({ ...value, domicilio: e.target.value })} /></label>
  </fieldset>
}

export function FacturaResumen({ comprobante: c, detalle = false }: { comprobante: ComprobanteFiscal; detalle?: boolean }) {
  const e = c.datos.emision
  return <div className="overflow-hidden rounded-xl border border-slate-200 bg-white text-sm shadow-sm">
    <div className="space-y-2 border-b border-blue-100 bg-blue-50 p-5">
      <p className="text-lg font-bold text-slate-900">{c.tipo === 3 ? 'Nota de crédito A' : 'Factura A'} · {c.numeroCompleto || 'Borrador — sin validez fiscal'}</p>
      <p>{c.datos.emisor.razonSocial} · CUIT {c.datos.emisor.cuit} · PV {String(c.puntoVenta).padStart(5, '0')}</p>
      <p className="font-semibold text-blue-800">{c.ambiente === 'production' ? 'Producción' : 'HOMOLOGACIÓN — PRUEBA'}</p>
    </div>
    <div className="grid gap-5 p-5 sm:grid-cols-2">
      <div className="space-y-1"><h3 className="font-semibold text-slate-500">Receptor</h3><p className="font-semibold">{c.datos.receptor.razonSocial}</p><p>CUIT {c.datos.receptor.cuit}</p><p>{c.datos.receptor.domicilio}</p><p>{condicionIvaLabels[c.datos.receptor.condicionIva]}</p></div>
      <div className="space-y-1"><h3 className="font-semibold text-slate-500">Datos de emisión</h3><p>Fecha: {fechaFiscal(c.fecha)}</p><p>{conceptoLabels[e?.concepto ?? 1]}</p>
        {e && e.concepto !== 1 && <><p>Período: {fechaFiscal(e.servicioDesde)} al {fechaFiscal(e.servicioHasta)}</p><p>Vencimiento de pago: {fechaFiscal(e.vencimientoPago)}</p></>}
        {e?.actividades?.map(a => <p key={a.id}>{a.id} · {a.descripcion}</p>)}
      </div>
    </div>
    <div className="border-y border-slate-200"><h3 className="px-5 py-3 font-semibold">Detalle de ítems</h3><div className="overflow-x-auto">
      <table className="w-full text-left"><thead className="bg-slate-100 text-xs text-slate-600"><tr><th className="px-5 py-3">Descripción</th><th className="p-3 text-right">Cantidad</th><th className="p-3">Unidad</th><th className="p-3 text-right">Precio unitario neto (sin IVA)</th><th className="px-5 py-3 text-right">Importe neto</th>{detalle && <><th className="p-3 text-right">IVA</th><th className="p-3 text-right">Total</th></>}</tr></thead>
        <tbody className="divide-y divide-slate-100">{c.datos.items.map((i, index) => <tr key={index} className="even:bg-slate-50"><td className="min-w-40 whitespace-pre-wrap break-words px-5 py-3">{i.descripcion}</td><td className="p-3 text-right tabular-nums">{i.cantidad}</td><td className="p-3">{unidadesFactura[i.unidad] || i.unidad}</td><td className="whitespace-nowrap p-3 text-right tabular-nums">{formatPesoFiscal(i.precio)}</td><td className="whitespace-nowrap px-5 py-3 text-right font-medium tabular-nums">{formatPesoFiscal(i.neto)}</td>{detalle && <><td className="p-3 text-right whitespace-nowrap">{formatPesoFiscal(i.iva)}</td><td className="p-3 text-right whitespace-nowrap">{formatPesoFiscal(i.neto + i.iva)}</td></>}</tr>)}</tbody>
      </table>
    </div></div>
    <div className="grid gap-5 p-5 sm:grid-cols-2"><div>{c.datos.observaciones && <><h3 className="mb-2 font-semibold text-slate-500">Observaciones</h3><p className="whitespace-pre-wrap break-words">{c.datos.observaciones}</p></>}</div>
      <dl className="space-y-2 rounded-lg bg-blue-50 p-4"><div className="flex justify-between gap-4"><dt>Neto</dt><dd>{formatPesoFiscal(c.neto)}</dd></div><div className="flex justify-between gap-4"><dt>IVA 21%</dt><dd>{formatPesoFiscal(c.iva)}</dd></div><div className="flex justify-between gap-4 border-t border-blue-200 pt-3 text-lg font-bold"><dt>Total</dt><dd>{formatPesoFiscal(c.total)}</dd></div></dl>
    </div>
  </div>
}

export function FacturaEditor({ items, value, onChange }: { items: ItemVenta[]; value: DatosFactura; onChange: (datos: DatosFactura) => void }) {
  return <section className="rounded-xl border border-gray-200 bg-white p-6 space-y-4">
    <h2 className="font-semibold">Datos de facturación</h2>
    <p className="text-sm text-gray-600">Los cambios de este bloque se aplican a la factura. Las descripciones del remito y del catálogo se conservan.</p>
    <ReceptorFields required value={value.receptor} onChange={receptor => onChange({ ...value, receptor })} />
    {items.map(i => <label key={i.id} className="block text-sm">Descripción fiscal · {i.cantidad} × {i.descripcion}
      <input required className={field} maxLength={300} value={value.descripciones[i.id] ?? i.descripcion} onChange={e => onChange({ ...value, descripciones: { ...value.descripciones, [i.id]: e.target.value } })} />
    </label>)}
    <label className="block text-sm">Observaciones de la factura<textarea className={field} maxLength={500} value={value.observaciones} onChange={e => onChange({ ...value, observaciones: e.target.value })} /></label>
  </section>
}
