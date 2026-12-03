'use client'

import { useEffect, useRef, useState } from 'react'
import Link from 'next/link'
import { useSearchParams } from 'next/navigation'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { api } from '@/lib/api'
import { today, formatPeso } from '@/lib/format'
import { ComprobanteFiscal, FiscalConfig, ReceptorFiscal, receptorCliente, fiscalLabels, condicionIvaLabels, roundMoney } from '@/lib/facturacion'
import { FacturaResumen, ReceptorFields } from './FacturaEditor'
import { PdfButton } from './PdfButton'

interface Row { key: string; productoId: string | null; descripcion: string; unidad: string; cantidad: number; precioUnitario: number }
const emptyRow = (): Row => ({ key: crypto.randomUUID(), productoId: null, descripcion: '', unidad: 'kg', cantidad: 1, precioUnitario: 0 })
const field = 'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm'
const button = 'rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-semibold disabled:opacity-50'
const primary = 'rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50'

export function FacturaLibreForm() {
  const { canManageData } = useAuth()
  const { data } = useData()
  const search = useSearchParams()
  const sourceId = search.get('comprobanteId')
  const action = search.get('accion')
  const recoveryKey = `kimar-factura-libre:${sourceId || 'nueva'}:${action || 'alta'}`
  const [source, setSource] = useState<ComprobanteFiscal | null>(null)
  const [config, setConfig] = useState<FiscalConfig | null>(null)
  const [clienteId, setClienteId] = useState('')
  const [receptor, setReceptor] = useState<ReceptorFiscal>({ razonSocial: '', cuit: '', condicionIva: 0, domicilio: '' })
  const [rows, setRows] = useState<Row[]>([])
  const [fecha, setFecha] = useState(today())
  const [observaciones, setObservaciones] = useState('')
  const [preview, setPreview] = useState<ComprobanteFiscal | null>(null)
  const [result, setResult] = useState<ComprobanteFiscal | null>(null)
  const [operationId, setOperationId] = useState('')
  const [attempted, setAttempted] = useState(false)
  const [busy, setBusy] = useState(false)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [waiting, setWaiting] = useState(false)
  const submitLock = useRef(false)
  const isNc = source?.tipo === 3

  useEffect(() => {
    if (!canManageData) return
    let active = true
    setLoading(true); setSource(null); setPreview(null); setResult(null); setError(''); setAttempted(false)
    async function load() {
      try {
        if ((sourceId && !['corregir', 'reemplazar'].includes(action || '')) || (!sourceId && action)) throw new Error('Acción inválida.')
        const cfg = await api.get<FiscalConfig>('/api/facturacion/configuracion')
        if (!active) return
        setConfig(cfg)
        if (sourceId) {
          const c = await api.get<ComprobanteFiscal>(`/api/facturacion/${sourceId}`)
          if (!active) return
          if (c.origen !== 'libre') throw new Error('Este formulario corresponde a facturas libres.')
          setSource(c); setClienteId(c.clienteId || ''); setReceptor(c.datos.receptor); setObservaciones(c.datos.observaciones || '')
          setRows(c.datos.items.map(i => ({ key: crypto.randomUUID(), productoId: i.productoId || null, descripcion: i.descripcion, unidad: i.unidad, cantidad: i.cantidad, precioUnitario: i.precio })))
        } else setRows([emptyRow()])
        const saved = sessionStorage.getItem(recoveryKey)
        if (saved) {
          const recovery = JSON.parse(saved) as { revisionId: string; operacionId: string }
          const c = await api.get<ComprobanteFiscal>(`/api/facturacion/${recovery.revisionId}`)
          if (!active) return
          setPreview(c); setOperationId(recovery.operacionId); setAttempted(true)
        }
      } catch (e) { if (active) setError(e instanceof Error ? e.message : 'No se pudo cargar el formulario.') }
      finally { if (active) setLoading(false) }
    }
    load()
    return () => { active = false }
  }, [canManageData, sourceId, action, recoveryKey])

  const resultId = result?.id
  useEffect(() => {
    if (!resultId) return
    let active = true
    const started = Date.now()
    let timer: ReturnType<typeof setTimeout>
    setWaiting(true)
    async function poll() {
      try {
        const c = await api.get<ComprobanteFiscal>(`/api/facturacion/${resultId}`)
        if (!active) return
        setResult(c)
        if (['autorizado', 'rechazado', 'requiere_atencion'].includes(c.estado) || Date.now() - started >= 30000) { setWaiting(false); return }
        timer = setTimeout(poll, 1500)
      } catch { if (active) setWaiting(false) }
    }
    timer = setTimeout(poll, 1500)
    return () => { active = false; clearTimeout(timer) }
  }, [resultId])

  function updateRow(key: string, patch: Partial<Row>) { setRows(previous => previous.map(r => r.key === key ? { ...r, ...patch } : r)) }
  async function review() {
    if (submitLock.current) return
    submitLock.current = true; setBusy(true); setError('')
    try {
      const c = await api.post<ComprobanteFiscal>('/api/facturacion/libres/preview', {
        clienteId: clienteId || null, receptor, fecha, observaciones,
        items: rows.map(r => ({ productoId: r.productoId, descripcion: r.descripcion, unidad: r.unidad, cantidad: r.cantidad, precioUnitario: r.precioUnitario })), comprobanteId: sourceId, accion: action,
      })
      setPreview(c); setOperationId(crypto.randomUUID()); setAttempted(false)
    } catch (e) { setError(e instanceof Error ? e.message : 'No se pudo revisar la factura.') }
    finally { submitLock.current = false; setBusy(false) }
  }
  async function confirm() {
    if (!preview || submitLock.current) return
    submitLock.current = true; setBusy(true); setError(''); setAttempted(true)
    try {
      const request = { revisionId: preview.id, operacionId: operationId }
      sessionStorage.setItem(recoveryKey, JSON.stringify(request))
      const c = await api.post<ComprobanteFiscal>('/api/facturacion/libres', request)
      sessionStorage.removeItem(recoveryKey)
      setResult(c)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'No se pudo confirmar. Reintentá con el mismo botón.')
      // A definite validation response did not enqueue an emission. Network errors retain the same operation.
      const status = (e as { status?: number }).status
      if (status === 400 || status === 409) { sessionStorage.removeItem(recoveryKey); setAttempted(false) }
    } finally { submitLock.current = false; setBusy(false) }
  }

  if (!canManageData) return <p>No tenés acceso a Facturación.</p>
  if (loading) return <p>Cargando formulario…</p>
  const neto = rows.reduce((sum, r) => sum + roundMoney(r.cantidad * r.precioUnitario), 0)
  const title = action === 'reemplazar' ? 'Factura libre de reemplazo' : action === 'corregir' ? 'Corregir comprobante libre' : 'Nueva factura libre'
  if (result) return <section className="mx-auto max-w-4xl space-y-4">
    <h1 className="text-2xl font-semibold">{waiting ? 'Generando comprobante…' : fiscalLabels[result.estado] || result.estado}</h1>
    <FacturaResumen comprobante={result} />
    {result.ultimoError && <p role="alert" className="rounded-lg bg-amber-50 p-3">{result.ultimoError}</p>}
    {!waiting && result.estado !== 'autorizado' && <p>La solicitud quedó registrada. Podés seguir su estado desde Facturación.</p>}
    {result.estado === 'autorizado' && !result.pdfDisponible && <p>El PDF se está preparando. Podés descargarlo desde Facturación cuando esté disponible.</p>}
    {error && <p role="alert">{error}</p>}
    <div className="flex flex-wrap gap-3"><Link className={button} href="/interno/facturacion">Volver a Facturación</Link>
      {result.pdfDisponible && <PdfButton onClick={() => api.download(`/api/facturacion/${result.id}/pdf`, `comprobante-${result.numeroCompleto}.pdf`).catch(e => setError(e.message))}>Descargar PDF</PdfButton>}
    </div>
  </section>
  return <section className="mx-auto max-w-5xl space-y-4">
    <h1 className="text-2xl font-semibold">{title}</h1>
    <p className="text-sm text-slate-600">Factura A · productos en pesos · precios netos e IVA 21%. Esta operación no modifica stock ni cuenta corriente.</p>
    {config && <p className="rounded-lg bg-blue-50 p-3 text-sm">{(source?.ambiente || config.ambiente) === 'production' ? 'Producción' : 'HOMOLOGACIÓN — PRUEBA'} · {source?.datos.emisor.razonSocial || config.emisor?.razonSocial || 'Emisor sin configurar'}</p>}
    {config?.error && !source && <p role="alert">{config.error}</p>}
    {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">{error}</p>}
    {preview ? <div className="space-y-4">
      <h2 className="text-lg font-semibold">Revisá los datos antes de emitir</h2>
      <FacturaResumen comprobante={preview} />
      <p>Fecha: {preview.fecha} · Condición IVA: {condicionIvaLabels[preview.datos.receptor.condicionIva]}</p>
      {action === 'reemplazar' && <p>Se conserva el emisor original y el vínculo con la factura acreditada.</p>}
      {attempted && <p>Si no se confirmó la respuesta, reintentá aquí para recuperar la misma operación.</p>}
      <div className="flex flex-wrap gap-3"><button className={button} disabled={busy || attempted} onClick={() => setPreview(null)}>Volver y corregir</button>
        <button className={primary} disabled={busy} onClick={confirm}>{busy ? 'Confirmando…' : attempted ? 'Recuperar resultado de la emisión' : isNc ? 'Confirmar y emitir NC' : 'Confirmar y emitir factura'}</button></div>
    </div> : <form className="space-y-5" onSubmit={e => { e.preventDefault(); review() }}>
      <fieldset disabled={busy || !!isNc} className="space-y-4 rounded-xl border bg-white p-4">
        <legend className="px-1 font-semibold">Receptor</legend>
        <label className="block text-sm">Cliente (opcional)<select className={field} value={clienteId} onChange={e => {
          setClienteId(e.target.value)
          const client = data.clientes.find(c => c.id === e.target.value)
          if (client) setReceptor(receptorCliente(client))
        }}><option value="">Carga manual, sin cliente asociado</option>
          {data.clientes.filter(c => c.activo || c.id === clienteId).map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
        </select></label>
        <ReceptorFields value={receptor} onChange={setReceptor} required />
        <p className="text-xs text-slate-500">Los cambios se aplican solo a esta factura. Quitar el cliente conserva los datos cargados.</p>
      </fieldset>
      <fieldset disabled={busy || !!isNc} className="space-y-4 rounded-xl border bg-white p-4">
        <legend className="px-1 font-semibold">Productos</legend>
        {rows.map((row, index) => <div key={row.key} className="space-y-3 rounded-lg border p-3">
          <div className="flex items-center justify-between"><h3 className="font-medium">Ítem {index + 1}</h3><button type="button" className={button} disabled={rows.length === 1} onClick={() => setRows(rows.filter(r => r.key !== row.key))}>Quitar</button></div>
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="text-sm">Producto (opcional)<select className={field} value={row.productoId || ''} onChange={e => {
              const p = data.productos.find(p => p.id === e.target.value)
              updateRow(row.key, p ? { productoId: p.id, descripcion: p.nombre, unidad: p.unidad, precioUnitario: p.precioKg } : { productoId: null })
            }}><option value="">Ítem libre</option>{data.productos.filter(p => p.activo || p.id === row.productoId).map(p => <option key={p.id} value={p.id}>{p.nombre}</option>)}</select></label>
            <label className="text-sm">Descripción<input required maxLength={300} className={field} value={row.descripcion} onChange={e => updateRow(row.key, { descripcion: e.target.value })} /></label>
          </div>
          <div className="grid gap-3 sm:grid-cols-4">
            <label className="text-sm">Unidad<input required maxLength={20} className={field} value={row.unidad} onChange={e => updateRow(row.key, { unidad: e.target.value })} /></label>
            <label className="text-sm">Cantidad<input required type="number" min="0.01" max="1000000" step="0.01" className={field} value={row.cantidad || ''} onChange={e => updateRow(row.key, { cantidad: Number(e.target.value) })} /></label>
            <label className="text-sm">Precio unitario neto<input required type="number" min="0.01" max="100000000" step="0.01" className={field} value={row.precioUnitario || ''} onChange={e => updateRow(row.key, { precioUnitario: Number(e.target.value) })} /></label>
            <p className="self-end py-2 text-sm">Neto: {formatPeso(roundMoney(row.cantidad * row.precioUnitario))}</p>
          </div>
        </div>)}
        <button type="button" className={button} disabled={rows.length >= 200} onClick={() => setRows([...rows, emptyRow()])}>Agregar ítem</button>
      </fieldset>
      <fieldset disabled={busy} className="space-y-3">
        <label className="block text-sm">Fecha del comprobante<input required type="date" className={field} value={fecha} onChange={e => setFecha(e.target.value)} /></label>
        <label className="block text-sm">Observaciones<textarea maxLength={500} className={field} value={observaciones} onChange={e => setObservaciones(e.target.value)} /></label>
      </fieldset>
      <p className="rounded-lg bg-blue-50 p-4">Neto: {formatPeso(neto)} · IVA 21%: {formatPeso(roundMoney(neto * .21))} · <strong>Total: {formatPeso(roundMoney(neto + roundMoney(neto * .21)))}</strong></p>
      <div className="flex flex-wrap gap-3"><Link className={button} href="/interno/facturacion">Cancelar</Link><button className={primary} disabled={busy || rows.length === 0 || (!source && !!config?.error) || (!!sourceId && !source)}>{busy ? 'Preparando revisión…' : 'Revisar factura'}</button></div>
    </form>}
  </section>
}
