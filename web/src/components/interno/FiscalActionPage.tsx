'use client'
import { useRef, useState } from 'react'
import { useParams, useRouter } from 'next/navigation'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { api } from '@/lib/api'
import { notificar } from '@/lib/notificaciones'
import { formatPesoFiscal, today } from '@/lib/format'
import { ComprobanteFiscal } from '@/lib/facturacion'
import { opcionesNc } from '@/lib/notaCredito'
import { markWorkSaved } from '@/lib/workNavigation'
import { WorkPage, WorkActions, useWorkReturn } from './WorkPage'
import { QueryState, useApiQuery } from './QueryState'
import { FacturaResumen, ReceptorFields } from './FacturaEditor'
const button = 'inline-flex items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-100 disabled:opacity-50 disabled:cursor-not-allowed transition-colors'
const primary = 'inline-flex items-center justify-center rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white shadow-sm hover:bg-blue-800 disabled:opacity-50 disabled:cursor-not-allowed'
const creditButton = 'rounded-lg border border-amber-300 bg-amber-100 px-4 py-2 text-sm font-semibold text-amber-900 hover:bg-amber-200 disabled:opacity-50'

type Action = 'nc' | 'corregir' | 'reemplazar'
type Preview = { comprobante: ComprobanteFiscal; huellaVenta: string; sinCambios: boolean }
export default function FiscalActionPage({ action }: { action: Action }) {
  const { id } = useParams<{ id: string }>(); const { canManageData } = useAuth()
  const query = useApiQuery<ComprobanteFiscal | Preview>(canManageData ? '/api/facturacion/' + id + (action === 'reemplazar' ? '/reemplazo-preview' : '') : null)
  const result = query.data
  return <QueryState loading={query.loading} error={query.error} retry={query.retry}>{result && <FiscalAction key={id + action} action={action} c={'comprobante' in result ? result.comprobante : result} preview={'comprobante' in result ? result : undefined} />}{!canManageData && <p>No tenés acceso a Facturación.</p>}</QueryState>
}
function FiscalAction({ c, action, preview }: { c: ComprobanteFiscal; action: Action; preview?: Preview }) {
  const router = useRouter(); const { refresh } = useData(); const { back } = useWorkReturn('/interno/facturacion')
  const selected = { c, action }; const huellaVenta = preview?.huellaVenta; const sinCambios = preview?.sinCambios
  const [confirmarSinCambios, setConfirmarSinCambios] = useState(false)
  const [motivo, setMotivo] = useState(''); const [efecto, setEfecto] = useState('')
  const [vencimientoNc, setVencimientoNc] = useState((c.datos.emision?.vencimientoPago || '') > today() ? c.datos.emision!.vencimientoPago! : today())
  const [receptor, setReceptor] = useState(c.datos.receptor)
  const [descripciones, setDescripciones] = useState(c.datos.items.map(i => i.descripcion))
  const [observaciones, setObservaciones] = useState(c.datos.observaciones || '')
  const [fecha, setFecha] = useState(today()); const [error, setError] = useState(''); const [busy, setBusy] = useState(false); const gate = useRef(false)
  async function run(fn: () => Promise<unknown>, message: string) {
    if (gate.current) return
    gate.current = true; setBusy(true); setError('')
    try { await fn(); markWorkSaved(); notificar(message); refresh(); back() }
    catch (e) { setError(e instanceof Error ? e.message : 'No se pudo completar la operación') }
    finally { gate.current = false; setBusy(false) }
  }
  return <WorkPage title={action === 'nc' ? 'Emitir nota de crédito total' : 'Revisar y confirmar factura'} fallback="/interno/facturacion" editable busy={busy}>
    <fieldset disabled={busy} className="min-w-0 space-y-5">
          {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">{error}</p>}
          <div className="rounded-xl border bg-blue-50 p-4"><p className="font-semibold">{selected.c.numeroCompleto || 'Comprobante sin número'} · {selected.c.datos.receptor.razonSocial}</p><p>{selected.c.origen === 'libre' ? 'Factura libre' : 'Asociada a venta'} · Total: <strong>{formatPesoFiscal(selected.c.total)}</strong></p></div>
          {selected.action === 'reemplazar' && sinCambios && !confirmarSinCambios && <div className="space-y-3 rounded-lg border border-amber-300 bg-amber-50 p-4" role="alert">
            <p>La venta no ha sido modificada respecto a lo reflejado en la factura original. Ajustá los productos que hagan falta para emitir una factura de reemplazo actualizada.</p>
            <div className="flex flex-wrap gap-2"><button className={primary} onClick={() => setConfirmarSinCambios(true)}>Emitir de todas formas</button><button className={button} onClick={() => { router.push('/interno/ventas/' + selected.c.ventaId + '#productos'); document.getElementById('productos')?.scrollIntoView({ behavior: 'smooth' }) }}>Editar venta</button></div>
          </div>}
          {selected.action === 'nc' && <div className="space-y-5 rounded-xl border bg-white p-5">
            {efecto !== "anular_venta" && <label className="block text-sm">Motivo<textarea className="w-full border rounded p-2" value={motivo} maxLength={500} onChange={e => setMotivo(e.target.value)} /></label>}
            <fieldset className="space-y-3"><legend className="mb-2 font-semibold">¿Qué necesitás hacer?</legend>
              {opcionesNc(selected.c.origen).map(o => <label key={o.value} className={`flex cursor-pointer gap-3 rounded-xl border p-4 ${efecto === o.value ? 'border-blue-600 bg-blue-50' : 'bg-white'}`}><input type="radio" name="efecto" value={o.value} checked={efecto === o.value} onChange={() => setEfecto(o.value)} /><span><strong className="block">{o.label}</strong><span className="mt-1 block text-sm text-slate-600">{o.description}</span></span></label>)}
            </fieldset>
            <p className="text-sm">Se emitirá una NC por el total. No devuelve mercadería al stock ni reintegra dinero automáticamente.</p>
            {(selected.c.datos.emision?.concepto ?? 1) !== 1 && <label className="block text-sm">Vencimiento de pago de la NC<input type="date" min={today()} className="mt-1 w-full rounded-lg border p-2" value={vencimientoNc} onChange={e => setVencimientoNc(e.target.value)} /><span className="text-xs text-slate-500">La NC conserva el período de servicios. Revisá este vencimiento, que no puede ser anterior a la fecha de emisión de hoy.</span></label>}

          </div>}
          {['corregir', 'reemplazar'].includes(selected.action) && !(selected.action === 'reemplazar' && sinCambios && !confirmarSinCambios) && <div className="space-y-3">
            <ReceptorFields value={receptor} onChange={setReceptor} disabled={busy || selected.c.tipo === 3} />
            <label className="block text-sm">Fecha confirmada<input className="block border rounded p-2" type="date" value={fecha} onChange={e => setFecha(e.target.value)} /></label>
            {descripciones.map((d, i) => <label key={i} className="block text-sm">Descripción fiscal {i + 1}<input className="w-full border rounded p-2" maxLength={300} value={d} onChange={e => setDescripciones(p => p.map((v, n) => n === i ? e.target.value : v))} /></label>)}
            <label className="block text-sm">Observaciones<textarea className="w-full border rounded p-2" maxLength={500} value={observaciones} onChange={e => setObservaciones(e.target.value)} /></label>
            <p className="text-sm">{selected.action === 'reemplazar' ? 'Los productos e importes corresponden a la venta guardada. Se conserva el emisor original.' : 'Los importes se conservan. La emisión usará el emisor original y los datos confirmados arriba.'}</p>

          </div>}

    </fieldset>
    <details className="rounded-xl border bg-white p-4"><summary className="cursor-pointer font-semibold">Ver detalle de la factura</summary><div className="mt-4"><FacturaResumen comprobante={c} /></div></details>
    <WorkActions>{efecto === "anular_venta" && c.ventaId ? <button className={creditButton} onClick={() => router.push("/interno/ventas/" + c.ventaId + "?anular=1")}>Revisar anulación de venta</button> : action === 'nc' ? <button className={creditButton} disabled={busy || !motivo.trim() || !efecto || ((selected.c.datos.emision?.concepto ?? 1) !== 1 && (!vencimientoNc || vencimientoNc < today()))} onClick={() => run(() => api.post(`/api/facturacion/${selected.c.id}/nota-credito`, { motivo, efectoComercial: efecto, vencimientoPago: (selected.c.datos.emision?.concepto ?? 1) !== 1 ? vencimientoNc : null }), 'Nota de crédito solicitada. Su efecto se aplica al autorizarse.')}>{busy ? 'Procesando…' : 'Confirmar y emitir NC total'}</button> : !(action === 'reemplazar' && sinCambios && !confirmarSinCambios) && <button className={primary} disabled={busy} onClick={() => run(() => api.post(`/api/facturacion/${selected.c.id}/${selected.action}`, { receptor, descripciones, observaciones, fecha, huellaVenta, confirmarSinCambios }), 'Datos confirmados. Emisión en cola.')}>{busy ? 'Procesando…' : 'Confirmar datos y solicitar emisión'}</button>}</WorkActions>
  </WorkPage>
}
