'use client'

import { useEffect, useRef, useState } from 'react'
import Link from 'next/link'
import { Plus, Trash2, ChevronDown, RefreshCw, LoaderCircle } from 'lucide-react'
import { useSearchParams } from 'next/navigation'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { api } from '@/lib/api'
import { today, formatPesoFiscal } from '@/lib/format'
import { ComprobanteFiscal, FiscalConfig, ReceptorFiscal, receptorCliente, fiscalLabels, roundMoney, ActividadFiscal, DatosEmision, conceptoLabels, unidadesFactura, fechaFiscal } from '@/lib/facturacion'
import { FacturaResumen, ReceptorFields } from './FacturaEditor'
import { safeReturn } from '@/lib/workNavigation'
import { PdfButton } from './PdfButton'

interface Row { key: string; productoId: string | null; descripcion: string; unidad: string; cantidad: number; precioUnitario: number }
const emptyRow = (): Row => ({ key: crypto.randomUUID(), productoId: null, descripcion: '', unidad: 'kg', cantidad: 1, precioUnitario: 0 })
const field = 'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm'
const button = 'rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-semibold disabled:opacity-50'
const primary = 'rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50'

function BloqueoEmision({ mensaje }: { mensaje: string }) {
  const dialog = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const modal = dialog.current!
    modal.showModal()
    const anterior = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => { modal.close(); document.body.style.overflow = anterior }
  }, [])
  return <dialog ref={dialog} aria-labelledby="titulo-emision" aria-describedby="estado-emision"
    onCancel={event => event.preventDefault()} className="m-auto w-[min(90vw,26rem)] rounded-2xl bg-white p-7 text-center shadow-xl backdrop:bg-slate-950/55">
    <LoaderCircle aria-hidden="true" className="mx-auto mb-4 size-10 animate-spin text-blue-700" />
    <h2 id="titulo-emision" className="text-xl font-semibold text-slate-900">Generando comprobante</h2>
    <p id="estado-emision" role="status" className="mt-2 text-sm text-slate-600">{mensaje}</p>
  </dialog>
}

const finalizado = (estado: string) => ['autorizado', 'rechazado', 'requiere_atencion'].includes(estado)

export function FacturaLibreForm() {
  const { canManageData } = useAuth()
  const { data } = useData()
  const search = useSearchParams()
  const returnTo = safeReturn(search.get('returnTo'), '/interno/facturacion')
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
  const [emision, setEmision] = useState<DatosEmision>({ concepto: 1, actividades: [] })
  const [actividades, setActividades] = useState<ActividadFiscal[]>([])
  const [activityError, setActivityError] = useState('')
  const [activityLoading, setActivityLoading] = useState(false)
  const [activityRefresh, setActivityRefresh] = useState(0)
  const activityInitialized = useRef(false)
  const formRef = useRef<HTMLFormElement>(null)
  const [expanded, setExpanded] = useState({ emision: true, receptor: true, items: true })
  function sectionHeader(id: keyof typeof expanded, title: string, summary: string) {
    return <button type="button" aria-expanded={expanded[id]} aria-controls={`section-${id}`} className="flex w-full items-center justify-between gap-3 rounded-t-xl bg-slate-50 p-4 text-left focus-visible:outline-blue-600" onClick={() => setExpanded(old => ({ ...old, [id]: !old[id] }))}>
      <span><span className="block font-semibold text-slate-900">{title}</span><span className="mt-1 block text-xs font-normal text-slate-500">{summary}</span></span><ChevronDown aria-hidden="true" size={20} className={`shrink-0 transition-transform ${expanded[id] ? 'rotate-180' : ''}`} />
    </button>
  }
  function validateForm() {
    const invalid = formRef.current?.querySelector<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>(':invalid')
    if (invalid) {
      setExpanded({ emision: true, receptor: true, items: true })
      requestAnimationFrame(() => { invalid.focus(); invalid.reportValidity() })
      return
    }
    review()
  }
  const [preview, setPreview] = useState<ComprobanteFiscal | null>(null)
  const [result, setResult] = useState<ComprobanteFiscal | null>(null)
  const [operationId, setOperationId] = useState('')
  const [attempted, setAttempted] = useState(false)
  const [busy, setBusy] = useState(false)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [consultaFallida, setConsultaFallida] = useState(false)
  const submitLock = useRef(false)
  const isNc = source?.tipo === 3

  useEffect(() => {
    if (!canManageData) return
    let active = true
    activityInitialized.current = false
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
          setEmision(c.datos.emision || { concepto: 1, actividades: [] })
          setRows(c.datos.items.map(i => ({ key: crypto.randomUUID(), productoId: i.productoId || null, descripcion: i.descripcion, unidad: i.unidad, cantidad: i.cantidad, precioUnitario: i.precio })))
        } else setRows([emptyRow()])
        const saved = sessionStorage.getItem(recoveryKey)
        if (saved) {
          const recovery = JSON.parse(saved) as { revisionId: string; operacionId: string; resultadoId?: string }
          const c = await api.get<ComprobanteFiscal>(`/api/facturacion/${recovery.resultadoId || recovery.revisionId}`)
          if (!active) return
          if (recovery.resultadoId) { setResult(c); return }
          setPreview(c); setOperationId(recovery.operacionId); setAttempted(true)
        }
      } catch (e) { if (active) setError(e instanceof Error ? e.message : 'No se pudo cargar el formulario.') }
      finally { if (active) setLoading(false) }
    }
    load()
    return () => { active = false }
  }, [canManageData, sourceId, action, recoveryKey])

  useEffect(() => {
    if (loading || !canManageData || (sourceId && !source)) return
    let active = true
    setActivityLoading(true); setActivityError('')
    api.get<ActividadFiscal[]>(`/api/facturacion/actividades${sourceId ? `?comprobanteId=${sourceId}` : ''}`)
      .then(list => {
        if (!active) return
        setActividades(list)
        if (!activityInitialized.current) {
          activityInitialized.current = true
          if (!sourceId && list.length) setEmision(old => ({ ...old, actividades: [list[0]] }))
        }
      })
      .catch(e => { if (active) setActivityError(e instanceof Error ? e.message : 'No se pudieron consultar las actividades.') })
      .finally(() => { if (active) setActivityLoading(false) })
    return () => { active = false }
  }, [loading, canManageData, sourceId, source, activityRefresh])

  const resultId = result?.id
  const terminado = !!result && finalizado(result.estado)
  useEffect(() => {
    if (!resultId) return
    if (terminado) { sessionStorage.removeItem(recoveryKey); return }
    let active = true
    let timer: ReturnType<typeof setTimeout>
    const abort = new AbortController()
    async function poll() {
      try {
        const c = await api.get<ComprobanteFiscal>(`/api/facturacion/${resultId}`, abort.signal)
        if (!active) return
        setConsultaFallida(false)
        setResult(c)
        if (!finalizado(c.estado)) timer = setTimeout(poll, c.ultimoError ? 10000 : 1500)
      } catch {
        if (!active) return
        setConsultaFallida(true)
        timer = setTimeout(poll, 5000)
      }
    }
    timer = setTimeout(poll, 1500)
    return () => { active = false; abort.abort(); clearTimeout(timer) }
  }, [resultId, terminado, recoveryKey])

  function updateRow(key: string, patch: Partial<Row>) { setRows(previous => previous.map(r => r.key === key ? { ...r, ...patch } : r)) }
  async function review() {
    if (submitLock.current) return
    // Una consulta tardía no debe cambiar los datos que ya se enviaron a revisión.
    activityInitialized.current = true
    submitLock.current = true; setBusy(true); setError('')
    try {
      const c = await api.post<ComprobanteFiscal>('/api/facturacion/libres/preview', {
        clienteId: clienteId || null, receptor, fecha, observaciones, emision,
        items: rows.map(r => ({ productoId: r.productoId, descripcion: r.descripcion, unidad: r.unidad, cantidad: r.cantidad, precioUnitario: r.precioUnitario })), comprobanteId: sourceId, accion: action,
      })
      setPreview(c); setOperationId(crypto.randomUUID()); setAttempted(false)
    } catch (e) { setExpanded({ emision: true, receptor: true, items: true }); setError(e instanceof Error ? e.message : 'No se pudo revisar la factura.') }
    finally { submitLock.current = false; setBusy(false) }
  }
  async function confirm() {
    if (!preview || submitLock.current) return
    submitLock.current = true; setBusy(true); setError(''); setAttempted(true)
    try {
      const request = { revisionId: preview.id, operacionId: operationId }
      sessionStorage.setItem(recoveryKey, JSON.stringify(request))
      const c = await api.post<ComprobanteFiscal>('/api/facturacion/libres', request)
      sessionStorage.setItem(recoveryKey, JSON.stringify({ ...request, resultadoId: c.id }))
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
  if ((busy && attempted) || (result && !terminado)) {
    let mensaje = 'Estamos esperando la autorización de ARCA. Mantené esta pantalla abierta.'
    if (consultaFallida) mensaje = 'Se interrumpió la consulta. Volveremos a verificar el estado de la misma solicitud en unos segundos.'
    else if (result?.ultimoError) mensaje = result.ultimoError + (result.proximoIntento ? ' Próxima consulta programada para las ' + new Date(result.proximoIntento).toLocaleTimeString('es-AR') + '.' : '')
    return <BloqueoEmision mensaje={mensaje} />
  }
  const neto = rows.reduce((sum, r) => sum + roundMoney(r.cantidad * r.precioUnitario), 0)
  const title = action === 'reemplazar' ? 'Factura libre de reemplazo' : action === 'corregir' ? 'Corregir comprobante libre' : 'Nueva factura libre'
  if (result) return <section className="mx-auto max-w-4xl space-y-4">
    <h1 className="text-2xl font-semibold">{fiscalLabels[result.estado] || result.estado}</h1>
    {result.estado === 'autorizado'
      ? <p role="status" className="rounded-lg bg-emerald-50 p-3 text-emerald-900">ARCA autorizó el comprobante {result.numeroCompleto} correctamente.</p>
      : <p role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">{result.estado === 'rechazado' ? 'ARCA rechazó el comprobante. Revisá el motivo antes de corregirlo.' : 'La emisión requiere atención. Revisá el estado en Facturación antes de volver a emitir.'}</p>}
    <FacturaResumen comprobante={result} />
    {result.ultimoError && <p role="alert" className="rounded-lg bg-amber-50 p-3">{result.ultimoError}</p>}
    {result.estado === 'autorizado' && !result.pdfDisponible && <p>El PDF se está preparando. Podés descargarlo desde Facturación cuando esté disponible.</p>}
    {error && <p role="alert">{error}</p>}
    <div className="flex flex-wrap gap-3"><Link className={button} href={returnTo}>Volver a Facturación</Link>
      {result.pdfDisponible && <PdfButton onClick={() => api.download(`/api/facturacion/${result.id}/pdf`, `comprobante-${result.numeroCompleto}.pdf`).catch(e => setError(e.message))}>Descargar PDF</PdfButton>}
    </div>
  </section>
  return <section className="mx-auto max-w-5xl space-y-4">
    <h1 className="text-2xl font-semibold">{title}</h1>
    <p className="text-sm text-slate-600">Factura A · pesos argentinos · precios netos e IVA 21%. Esta operación no modifica stock ni cuenta corriente.</p>
    {config && <p className="rounded-lg bg-blue-50 p-3 text-sm">{(source?.ambiente || config.ambiente) === 'production' ? 'Producción' : 'HOMOLOGACIÓN — PRUEBA'} · {source?.datos.emisor.razonSocial || config.emisor?.razonSocial || 'Emisor sin configurar'}</p>}
    {config?.error && !source && <p role="alert">{config.error}</p>}
    {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">{error}</p>}
    {preview ? <div className="space-y-4">
      <h2 className="text-lg font-semibold">Revisá los datos antes de emitir</h2>
      <FacturaResumen comprobante={preview} />
      {action === 'reemplazar' && <p>Se conserva el emisor original y el vínculo con la factura acreditada.</p>}
      {attempted && <p>Si no se confirmó la respuesta, reintentá aquí para recuperar la misma operación.</p>}
      <div className="flex flex-wrap gap-3"><button className={button} disabled={busy || attempted} onClick={() => setPreview(null)}>Volver y corregir</button>
        <button className={primary} disabled={busy} onClick={confirm}>{busy ? 'Confirmando…' : attempted ? 'Recuperar resultado de la emisión' : isNc ? 'Confirmar y emitir NC' : 'Confirmar y emitir factura'}</button></div>
    </div> : <form ref={formRef} noValidate className="space-y-5" onSubmit={e => { e.preventDefault(); validateForm() }}>
      <section className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
        {sectionHeader('emision', 'Datos de emisión', `${fechaFiscal(fecha)} · ${conceptoLabels[emision.concepto]}`)}
        <div id="section-emision" hidden={!expanded.emision} className="space-y-4 p-4">
          <fieldset disabled={busy} className="grid gap-4 sm:grid-cols-2">
            <label className="text-sm">Fecha del comprobante<input required type="date" className={field} value={fecha} onChange={e => setFecha(e.target.value)} /></label>
            <label className="text-sm">Conceptos a incluir<select disabled={!!isNc} className={field} value={emision.concepto} onChange={e => setEmision(old => ({ ...old, concepto: Number(e.target.value), servicioDesde: null, servicioHasta: null, vencimientoPago: null }))}>{Object.entries(conceptoLabels).map(([id, label]) => <option key={id} value={id}>{label}</option>)}</select></label>
          </fieldset>
          {emision.concepto !== 1 && <fieldset disabled={busy} className="grid gap-4 sm:grid-cols-3">
            <label className="text-sm">Servicio desde<input disabled={!!isNc} required type="date" className={field} value={emision.servicioDesde || ''} max={emision.servicioHasta || undefined} onChange={e => setEmision({ ...emision, servicioDesde: e.target.value })} /></label>
            <label className="text-sm">Servicio hasta<input disabled={!!isNc} required type="date" className={field} value={emision.servicioHasta || ''} min={emision.servicioDesde || undefined} onChange={e => setEmision({ ...emision, servicioHasta: e.target.value })} /></label>
            <label className="text-sm">Vencimiento de pago<input required type="date" className={field} value={emision.vencimientoPago || ''} min={fecha} onChange={e => setEmision({ ...emision, vencimientoPago: e.target.value })} /></label>
          </fieldset>}
          <fieldset disabled={busy || !!isNc} className="space-y-3 rounded-lg border border-slate-200 p-3">
            <legend className="px-1 text-sm font-medium">Actividades asociadas</legend>
            <p className="text-xs text-slate-500">Actividades habilitadas por ARCA para este emisor. Podés cambiar o quitar la selección para esta factura.</p>
            {activityLoading && <p role="status" className="text-sm">Consultando actividades…</p>}
            {activityError && <p role="alert" className="text-sm text-red-700">{activityError}</p>}
            {!activityLoading && !activityError && actividades.length === 0 && <p role="status" className="rounded-lg bg-slate-50 p-3 text-sm text-slate-600">{(source?.ambiente || config?.ambiente) === 'homologation'
              ? 'ARCA no devolvió actividades para este emisor en homologación. Podés continuar la prueba sin asociar actividades. Los datos de producción se consultan por separado.'
              : 'ARCA no devolvió actividades para este emisor en producción.'}</p>}
            {(emision.actividades || []).map(a => <div key={a.id} className="flex items-center gap-2 rounded-lg bg-blue-50 p-2 text-sm"><span className="flex-1">{a.id} · {a.descripcion}</span><button type="button" aria-label={`Quitar actividad ${a.id}`} className="rounded-lg p-2 text-red-700 hover:bg-red-100" onClick={() => setEmision({ ...emision, actividades: emision.actividades?.filter(x => x.id !== a.id) })}><Trash2 size={17} aria-hidden="true" /></button></div>)}
            <label className="block text-sm">Agregar actividad<select className={field} value="" disabled={activityLoading || actividades.length === 0} onChange={e => {
              const a = actividades.find(x => x.id === Number(e.target.value))
              if (a) setEmision({ ...emision, actividades: [...(emision.actividades || []), a] })
            }}><option value="">Seleccionar actividad…</option>{actividades.filter(a => !emision.actividades?.some(x => x.id === a.id)).map(a => <option key={a.id} value={a.id}>{a.id} · {a.descripcion}</option>)}</select></label>
            <button type="button" className={`${button} inline-flex items-center gap-2 hover:bg-slate-50`} disabled={activityLoading} onClick={() => setActivityRefresh(x => x + 1)}><RefreshCw size={16} aria-hidden="true" />{activityError ? 'Reintentar' : 'Actualizar actividades'}</button>
          </fieldset>
          <label className="block text-sm">Observaciones<textarea disabled={busy} maxLength={500} className={field} value={observaciones} onChange={e => setObservaciones(e.target.value)} /><span className="text-xs text-slate-500">Se incluyen en el PDF de la factura.</span></label>
        </div>
      </section>
      <section className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
        {sectionHeader('receptor', 'Receptor', receptor.razonSocial || 'Completá los datos del receptor')}
        <div id="section-receptor" hidden={!expanded.receptor}><fieldset disabled={busy || !!isNc} className="space-y-4 p-4">
        <label className="block text-sm">Cliente (opcional)<select className={field} value={clienteId} onChange={e => {
          setClienteId(e.target.value)
          const client = data.clientes.find(c => c.id === e.target.value)
          if (client) setReceptor(receptorCliente(client))
        }}><option value="">Carga manual, sin cliente asociado</option>
          {data.clientes.filter(c => c.activo || c.id === clienteId).map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
        </select></label>
        <ReceptorFields value={receptor} onChange={setReceptor} required />
        <p className="text-xs text-slate-500">Los cambios se aplican solo a esta factura. Quitar el cliente conserva los datos cargados.</p>
        </fieldset></div>
      </section>
      <section className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
        {sectionHeader('items', 'Detalle de ítems', `${rows.length} ítem${rows.length === 1 ? '' : 's'} · Neto ${formatPesoFiscal(neto)}`)}
        <div id="section-items" hidden={!expanded.items}><fieldset disabled={busy || !!isNc} className="space-y-4 p-4">
        {rows.map((row, index) => <div key={row.key} className="space-y-3 rounded-lg border p-3">
          <div className="flex items-center justify-between"><h3 className="font-medium">Ítem {index + 1}</h3><button type="button" className="inline-flex items-center gap-2 rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm font-semibold text-red-700 hover:bg-red-100 disabled:cursor-not-allowed disabled:opacity-40" disabled={rows.length === 1} onClick={() => setRows(rows.filter(r => r.key !== row.key))}><Trash2 size={16} aria-hidden="true" />Quitar</button></div>
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="text-sm">Producto (opcional)<select className={field} value={row.productoId || ''} onChange={e => {
              const p = data.productos.find(p => p.id === e.target.value)
              updateRow(row.key, p ? { productoId: p.id, descripcion: p.nombre, unidad: p.unidad, precioUnitario: p.precioKg } : { ...emptyRow(), key: row.key })
            }}><option value="">Ítem libre</option>{data.productos.filter(p => p.activo || p.id === row.productoId).map(p => <option key={p.id} value={p.id}>{p.nombre}</option>)}</select></label>
            <label className="text-sm">Descripción<input required maxLength={300} className={field} value={row.descripcion} onChange={e => updateRow(row.key, { descripcion: e.target.value })} /></label>
          </div>
          <div className="grid gap-3 sm:grid-cols-4">
            <label className="text-sm">Unidad<select required className={field} value={row.unidad} onChange={e => updateRow(row.key, { unidad: e.target.value })}>{Object.entries(unidadesFactura).map(([value, label]) => <option key={value} value={value}>{label}</option>)}{!unidadesFactura[row.unidad] && <option value={row.unidad}>{row.unidad}</option>}</select></label>
            <label className="text-sm">Cantidad<input required type="number" min="0.01" max="1000000" step="0.01" className={field} value={row.cantidad || ''} onChange={e => updateRow(row.key, { cantidad: Number(e.target.value) })} /></label>
            <label className="text-sm">Precio unitario neto (sin IVA)<input required type="number" min="0.01" max="100000000" step="0.01" className={field} value={row.precioUnitario || ''} onChange={e => updateRow(row.key, { precioUnitario: Number(e.target.value) })} /></label>
            <p className="self-end py-2 text-sm">Neto: {formatPesoFiscal(roundMoney(row.cantidad * row.precioUnitario))}</p>
          </div>
        </div>)}
        <button type="button" className={`${primary} inline-flex items-center gap-2 hover:bg-blue-800`} disabled={rows.length >= 200} onClick={() => setRows([...rows, emptyRow()])}><Plus size={18} aria-hidden="true" />Agregar ítem</button>
        </fieldset></div>
      </section>
      <p className="rounded-lg bg-blue-50 p-4">Neto: {formatPesoFiscal(neto)} · IVA 21%: {formatPesoFiscal(roundMoney(neto * .21))} · <strong>Total: {formatPesoFiscal(roundMoney(neto + roundMoney(neto * .21)))}</strong></p>
      <div className="flex flex-wrap gap-3"><Link className={button} href={returnTo}>Cancelar</Link><button className={primary} disabled={busy || rows.length === 0 || (!source && !!config?.error) || (!!sourceId && !source)}>{busy ? 'Preparando revisión…' : 'Revisar factura'}</button></div>
    </form>}
  </section>
}
