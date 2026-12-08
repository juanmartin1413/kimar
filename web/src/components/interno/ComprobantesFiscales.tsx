'use client'

import { useCallback, useEffect, useRef, useState } from 'react'
import Link from 'next/link'
import { useRouter } from 'next/navigation'
import { PdfButton } from './PdfButton'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { notificar } from '@/lib/notificaciones'
import { api } from '@/lib/api'
import { formatPeso, formatFecha, today, addDaysIso } from '@/lib/format'
import { ComprobanteFiscal, FiscalConfig, fiscalLabels, fiscalStatusClass, ReceptorFiscal } from '@/lib/facturacion'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { FacturaResumen, ReceptorFields } from './FacturaEditor'

const button = 'inline-flex items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-100 disabled:opacity-50 disabled:cursor-not-allowed transition-colors'
const primary = 'inline-flex items-center justify-center rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white shadow-sm hover:bg-blue-800 disabled:opacity-50 disabled:cursor-not-allowed'
const creditButton = 'rounded-lg border border-amber-300 bg-amber-100 px-4 py-2 text-sm font-semibold text-amber-900 hover:bg-amber-200 disabled:opacity-50'
export function ComprobantesFiscales({ ventaId, onFiscalChange, cambiosSinGuardar = false }: { ventaId?: string; onFiscalChange?: () => void; cambiosSinGuardar?: boolean }) {
  const { canManageData } = useAuth()
  const router = useRouter()
  const [huellaVenta, setHuellaVenta] = useState<string>()
  const [sinCambios, setSinCambios] = useState(false)
  const [confirmarSinCambios, setConfirmarSinCambios] = useState(false)
  const { refresh, data } = useData()
  const [items, setItems] = useState<ComprobanteFiscal[]>([])
  const [relacionados, setRelacionados] = useState<ComprobanteFiscal[]>([])
  const [filtros, setFiltros] = useState(() => ({ fechaDesde: addDaysIso(today(), -6), fechaHasta: today(), clienteId: '', numero: '', origen: '', receptor: '' }))
  const [aplicados, setAplicados] = useState(filtros)
  const requestId = useRef(0)
  const [config, setConfig] = useState<FiscalConfig | null>(null)
  const [total, setTotal] = useState(0)
  const [pagina, setPagina] = useState(1)
  const [estado, setEstado] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [loading, setLoading] = useState(true)
  const [selected, setSelected] = useState<{ c: ComprobanteFiscal; action: 'nc' | 'corregir' | 'reemplazar' } | null>(null)
  const [detalle, setDetalle] = useState<ComprobanteFiscal | null>(null)
  const [motivo, setMotivo] = useState('')
  const [vencimientoNc, setVencimientoNc] = useState(today())
  const [efecto, setEfecto] = useState('')
  const [receptor, setReceptor] = useState<ReceptorFiscal>({ razonSocial: '', cuit: '', condicionIva: 0, domicilio: '' })
  const [descripciones, setDescripciones] = useState<string[]>([])
  const [observaciones, setObservaciones] = useState('')
  const [fecha, setFecha] = useState(today())
  const load = useCallback(async () => {
    const current = ++requestId.current
    const query = new URLSearchParams({ pagina: String(pagina) })
    if (ventaId) query.set('ventaId', ventaId)
    else {
      Object.entries(aplicados).forEach(([key, value]) => { if (value.trim()) query.set(key, value.trim()) })
      if (!aplicados.fechaDesde && !aplicados.fechaHasta) query.set('todasFechas', 'true')
    }
    if (estado) query.set('estado', estado)
    const result = await api.get<{ items: ComprobanteFiscal[]; total: number; relacionados: ComprobanteFiscal[] }>(`/api/facturacion?${query}`)
    if (current !== requestId.current) return
    setItems(result.items); setRelacionados(result.relacionados); setTotal(result.total); setLoading(false)
  }, [pagina, estado, ventaId, aplicados])
  useEffect(() => {
    if (!canManageData) return
    setLoading(true); setError('')
    let active = true
    const requests = requestId
    const run = () => load().catch(e => { if (active) { setError(e.message); setLoading(false) } })
    run()
    const timer = setInterval(run, 15000)
    api.get<FiscalConfig>('/api/facturacion/configuracion').then(setConfig).catch(e => setError(e.message))
    return () => { active = false; ++requests.current; clearInterval(timer) }
  }, [load, canManageData])
  async function open(c: ComprobanteFiscal, action: 'nc' | 'corregir' | 'reemplazar') {
    if (c.origen === 'libre' && action !== 'nc') {
      router.push(`/interno/facturacion/nueva?comprobanteId=${c.id}&accion=${action}`)
      return
    }
    setConfirmarSinCambios(false); setSinCambios(false); setHuellaVenta(undefined)
    if (action === 'reemplazar') {
      if (cambiosSinGuardar) { setError('Guardá los cambios de la venta antes de emitir la factura de reemplazo.'); return }
      setBusy(true)
      try {
        const preview = await api.get<{ comprobante: ComprobanteFiscal; huellaVenta: string; sinCambios: boolean }>('/api/facturacion/' + c.id + '/reemplazo-preview')
        c = preview.comprobante; setHuellaVenta(preview.huellaVenta); setSinCambios(preview.sinCambios)
      } catch (e) { setError(e instanceof Error ? e.message : 'No se pudo preparar el reemplazo'); return }
      finally { setBusy(false) }
    }
    setSelected({ c, action }); setMotivo(''); setEfecto(''); setReceptor(c.datos.receptor)
    setVencimientoNc((c.datos.emision?.vencimientoPago || '') > today() ? c.datos.emision!.vencimientoPago! : today())
    setDescripciones(c.datos.items.map(i => i.descripcion)); setObservaciones(c.datos.observaciones || ''); setFecha(today()); setError('')
  }
  async function run(fn: () => Promise<unknown>, message: string) {
    setBusy(true); setError('')
    try { await fn(); notificar(message); setSelected(null); await load(); refresh(); onFiscalChange?.() }
    catch (e) { setError(e instanceof Error ? e.message : 'No se pudo completar la operación') }
    finally { setBusy(false) }
  }
  if (!canManageData) return <p>No tenés acceso a Facturación.</p>
  return <section className="space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <h2 className="text-xl font-semibold">{ventaId ? 'Comprobantes fiscales' : 'Facturación'}</h2>
      {!ventaId && <Link className={primary} href="/interno/facturacion/nueva">Nueva factura libre</Link>}
      <button className={button} onClick={() => run(load, 'Listado actualizado')} disabled={busy}>Actualizar</button>
    </div>
    {config && !ventaId && <div className="rounded-lg border bg-blue-50 p-3 text-sm">
      <p className="font-semibold">{config.ambiente === 'production' ? 'Producción' : 'HOMOLOGACIÓN — PRUEBA'} · {config.emisor?.razonSocial || 'Emisor sin configurar'}</p>
      <p>Reintentos cada {config.reintentoMinutos} minutos, sin límite para errores transitorios.</p>
      {config.error && <p className="text-amber-800">{config.error}</p>}
    </div>}
    {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">{error}</p>}
    {!ventaId && <form className="rounded-xl border border-slate-200 bg-white p-4 space-y-3" onSubmit={e => {
      e.preventDefault()
      if (filtros.fechaDesde && filtros.fechaHasta && filtros.fechaDesde > filtros.fechaHasta) { setError('Fecha desde no puede ser posterior a Fecha hasta.'); return }
      setError(''); setPagina(1); setAplicados({ ...filtros })
    }}>
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <label className="text-sm font-medium">Origen<select className="mt-1 block w-full rounded-lg border p-2" value={filtros.origen} onChange={e => setFiltros({ ...filtros, origen: e.target.value })}><option value="">Todos</option><option value="venta">Ventas</option><option value="libre">Facturas libres</option></select></label>
        <label className="text-sm font-medium">Receptor<input className="mt-1 block w-full rounded-lg border p-2" placeholder="Razón social o CUIT" value={filtros.receptor} onChange={e => setFiltros({ ...filtros, receptor: e.target.value })} /></label>
        <label className="text-sm font-medium">Fecha desde<input type="date" className="mt-1 block w-full rounded-lg border p-2" value={filtros.fechaDesde} max={filtros.fechaHasta || undefined} onChange={e => setFiltros({ ...filtros, fechaDesde: e.target.value })} /></label>
        <label className="text-sm font-medium">Fecha hasta<input type="date" className="mt-1 block w-full rounded-lg border p-2" value={filtros.fechaHasta} min={filtros.fechaDesde || undefined} onChange={e => setFiltros({ ...filtros, fechaHasta: e.target.value })} /></label>
        <label className="text-sm font-medium">Cliente<select className="mt-1 block w-full rounded-lg border p-2" value={filtros.clienteId} onChange={e => setFiltros({ ...filtros, clienteId: e.target.value })}>
          <option value="">Todos los clientes</option>{[...data.clientes].sort((a, b) => a.nombre.localeCompare(b.nombre, 'es')).map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
        </select></label>
        <label className="text-sm font-medium">Número de comprobante<input className="mt-1 block w-full rounded-lg border p-2" placeholder="123 o 00001-00000123" maxLength={30} value={filtros.numero} onChange={e => setFiltros({ ...filtros, numero: e.target.value })} /></label>
      </div>
      <div className="flex flex-wrap items-end gap-3"><label className="block text-sm">Estado <select className="rounded-lg border p-2" value={estado} onChange={e => { setEstado(e.target.value); setPagina(1) }}>
      <option value="">Todos</option>{Object.entries(fiscalLabels).filter(([id]) => id !== 'borrador').map(([id, label]) => <option key={id} value={id}>{label}</option>)}
      </select></label><button type="submit" className={primary}>Aplicar filtros</button><button type="button" className={button} onClick={() => {
        const defaults = { fechaDesde: addDaysIso(today(), -6), fechaHasta: today(), clienteId: '', numero: '', origen: '', receptor: '' }
        setFiltros(defaults); setAplicados(defaults); setEstado(''); setPagina(1)
      }}>Últimos 7 días</button></div>
      <p className="text-xs text-slate-500">Fechas de emisión, inclusive. Para consultar todo el historial, dejá ambas fechas vacías.</p>
      {!loading && <p className="text-sm text-slate-600">{total} comprobantes encontrados</p>}
    </form>}
    {loading ? <p>Cargando comprobantes…</p> : !items.length ? (error ? null : <p className="text-gray-500">Sin comprobantes fiscales.</p>) : items.map(c => {
      const nc = relacionados.find(n => n.comprobanteOrigenId === c.id && n.estado === 'autorizado') ?? relacionados.find(n => n.comprobanteOrigenId === c.id)
      const old = c.estado !== 'autorizado' && Date.now() - Date.parse(c.fechaCreacion) > 3600000
      return <article key={c.id} className={`rounded-xl border p-4 space-y-3 ${old ? 'border-amber-400 bg-amber-50' : 'bg-white border-gray-200'}`}>
        <div className="flex flex-wrap justify-between gap-2">
          <div><p className="font-bold">{c.tipo === 3 ? 'NC' : 'FC'} A · {c.numeroCompleto || 'Sin número autorizado'}</p>
            <p className="text-xs font-semibold text-slate-500">{c.origen === 'libre' ? 'Factura libre' : 'Asociada a venta'}</p>
            <p className="text-sm">{c.datos.receptor.razonSocial} · {formatFecha(c.fecha)} · {formatPeso(c.total)}</p></div>
          <span className={`self-start rounded-full px-3 py-1 text-xs font-semibold ${fiscalStatusClass(c.estado, nc?.estado === 'autorizado')}`}>{nc?.estado === 'autorizado' ? 'Acreditada totalmente' : fiscalLabels[c.estado] || c.estado}</span>
        </div>
        {c.estado !== 'autorizado' && (c.ultimoError || old) && <details className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-900">
          <summary className="cursor-pointer font-medium">{['rechazado', 'requiere_atencion'].includes(c.estado) ? 'Revisar motivo' : 'Información de la emisión pendiente'}</summary>
          {c.ultimoError && <p className="mt-2">{c.ultimoError}</p>}
          {c.proximoIntento && <p className="mt-2">Próximo intento: {new Date(c.proximoIntento).toLocaleString('es-AR')}</p>}
          {old && <p className="mt-2">Pendiente hace más de una hora. {c.proximoIntento ? 'Los reintentos siguen activos.' : 'Requiere revisión.'}</p>}
        </details>}
        {c.errorPdf && <p className="text-sm text-amber-800">El comprobante está autorizado. El PDF todavía no está disponible.</p>}
        <div className="flex flex-wrap gap-2">
          <button className={button} onClick={() => setDetalle(c)}>Ver detalle</button>
          {c.pdfDisponible && <PdfButton disabled={busy} onClick={() => run(() => api.download(`/api/facturacion/${c.id}/pdf`, `${c.tipo === 3 ? 'NC' : 'FC'}-A-${c.numeroCompleto}.pdf`), 'PDF descargado')}>Descargar PDF</PdfButton>}
          {c.estado !== 'rechazado' && c.estado !== 'en_proceso' && (c.estado !== 'autorizado' || !c.pdfDisponible || c.errorPdf) && <button disabled={busy} className={button} onClick={() => run(() => api.post(`/api/facturacion/${c.id}/reintentar`), 'Reintento solicitado. El proceso continuará en segundo plano.')}>{c.estado === 'autorizado' ? 'Regenerar PDF' : 'Reintentar ahora'}</button>}
          {['rechazado', 'requiere_atencion'].includes(c.estado) && !c.numero && <button className={button} onClick={() => open(c, 'corregir')}>Corregir y confirmar</button>}
          {canManageData && c.tipo === 1 && c.estado === 'autorizado' && !nc && <button disabled={busy} className={creditButton} onClick={() => open(c, 'nc')}>Emitir NC total</button>}
          {canManageData && c.tipo === 1 && nc?.estado === 'autorizado' && nc.efectoComercial === 'correccion_fiscal' && !relacionados.some(r => r.reemplazaId === c.id) && <button disabled={busy} className={primary} onClick={() => open(c, 'reemplazar')}>Emitir factura de reemplazo</button>}
          {!ventaId && c.ventaId && <Link className={button} href={`/interno/ventas/${c.ventaId}`}>Ver venta</Link>}
        </div>
      </article>
    })}
    {total > 50 && <div className="flex items-center gap-3"><button className={button} disabled={pagina === 1} onClick={() => setPagina(p => p - 1)}>Anterior</button><span>Página {pagina}</span><button className={button} disabled={pagina * 50 >= total} onClick={() => setPagina(p => p + 1)}>Siguiente</button></div>}
    <Dialog open={!!selected} onOpenChange={v => { if (!v && !busy) setSelected(null) }}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-2xl">
        <DialogTitle>{selected?.action === 'nc' ? 'Confirmar nota de crédito total' : 'Revisar y confirmar factura'}</DialogTitle>
        {selected && <>
          {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">{error}</p>}
          <FacturaResumen comprobante={selected.c} />
          {selected.action === 'reemplazar' && sinCambios && !confirmarSinCambios && <div className="space-y-3 rounded-lg border border-amber-300 bg-amber-50 p-4" role="alert">
            <p>La venta no ha sido modificada respecto a lo reflejado en la factura original. Ajustá los productos que hagan falta para emitir una factura de reemplazo actualizada.</p>
            <div className="flex flex-wrap gap-2"><button className={primary} onClick={() => setConfirmarSinCambios(true)}>Emitir de todas formas</button><button className={button} onClick={() => { setSelected(null); router.push('/interno/ventas/' + selected.c.ventaId + '#productos'); document.getElementById('productos')?.scrollIntoView({ behavior: 'smooth' }) }}>Editar venta</button></div>
          </div>}
          {selected.action === 'nc' && <div className="space-y-3">
            <label className="block text-sm">Motivo<textarea className="w-full border rounded p-2" value={motivo} maxLength={500} onChange={e => setMotivo(e.target.value)} /></label>
            <label className="block text-sm">Efecto de la nota de crédito<select className="w-full border rounded p-2" value={efecto} onChange={e => setEfecto(e.target.value)}>
              <option value="">Seleccionar…</option>
              {selected.c.origen === 'libre' ? <><option value="anular_factura">Anular factura</option><option value="correccion_fiscal">Corregir y refacturar</option></> : <><option value="anular_venta">Anular la venta: descontar deuda / generar saldo a favor</option><option value="correccion_fiscal">Corregir factura: conservar venta y deuda, para refacturar</option></>}
            </select></label>
            <p className="text-sm">Se emitirá una NC por el total. No devuelve mercadería al stock ni reintegra dinero automáticamente.</p>
            {(selected.c.datos.emision?.concepto ?? 1) !== 1 && <label className="block text-sm">Vencimiento de pago de la NC<input type="date" min={today()} className="mt-1 w-full rounded-lg border p-2" value={vencimientoNc} onChange={e => setVencimientoNc(e.target.value)} /><span className="text-xs text-slate-500">La NC conserva el período de servicios. Revisá este vencimiento, que no puede ser anterior a la fecha de emisión de hoy.</span></label>}
            <button className={creditButton} disabled={busy || !motivo.trim() || !efecto || ((selected.c.datos.emision?.concepto ?? 1) !== 1 && (!vencimientoNc || vencimientoNc < today()))} onClick={() => run(() => api.post(`/api/facturacion/${selected.c.id}/nota-credito`, { motivo, efectoComercial: efecto, vencimientoPago: (selected.c.datos.emision?.concepto ?? 1) !== 1 ? vencimientoNc : null }), 'Nota de crédito solicitada. Su efecto se aplica al autorizarse.')}>{busy ? 'Procesando…' : 'Confirmar y emitir NC total'}</button>
          </div>}
          {['corregir', 'reemplazar'].includes(selected.action) && !(selected.action === 'reemplazar' && sinCambios && !confirmarSinCambios) && <div className="space-y-3">
            <ReceptorFields value={receptor} onChange={setReceptor} disabled={busy || selected.c.tipo === 3} />
            <label className="block text-sm">Fecha confirmada<input className="block border rounded p-2" type="date" value={fecha} onChange={e => setFecha(e.target.value)} /></label>
            {descripciones.map((d, i) => <label key={i} className="block text-sm">Descripción fiscal {i + 1}<input className="w-full border rounded p-2" maxLength={300} value={d} onChange={e => setDescripciones(p => p.map((v, n) => n === i ? e.target.value : v))} /></label>)}
            <label className="block text-sm">Observaciones<textarea className="w-full border rounded p-2" maxLength={500} value={observaciones} onChange={e => setObservaciones(e.target.value)} /></label>
            <p className="text-sm">{selected.action === 'reemplazar' ? 'Los productos e importes corresponden a la venta guardada. Se conserva el emisor original.' : 'Los importes se conservan. La emisión usará el emisor original y los datos confirmados arriba.'}</p>
            <button className={primary} disabled={busy} onClick={() => run(() => api.post(`/api/facturacion/${selected.c.id}/${selected.action}`, { receptor, descripciones, observaciones, fecha, huellaVenta, confirmarSinCambios }), 'Datos confirmados. Emisión en cola.')}>{busy ? 'Procesando…' : 'Confirmar datos y solicitar emisión'}</button>
          </div>}
        </>}
      </DialogContent>
    </Dialog>
    <Dialog open={!!detalle} onOpenChange={v => { if (!v) setDetalle(null) }}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-3xl">
        <DialogTitle>Detalle del comprobante</DialogTitle>
        {detalle && <>
          <FacturaResumen comprobante={detalle} />
          <p className="text-sm">Fecha: {formatFecha(detalle.fecha)} · {detalle.origen === 'libre' ? 'Factura libre' : 'Asociada a venta'}</p>
          <div className="overflow-x-auto"><table className="w-full text-left text-sm"><thead><tr><th>Descripción</th><th>Cantidad</th><th>Precio neto</th><th>IVA</th><th>Total</th></tr></thead><tbody>
            {detalle.datos.items.map((i, n) => <tr key={n} className="border-t"><td className="py-2">{i.descripcion}</td><td>{i.cantidad} {i.unidad}</td><td>{formatPeso(i.precio)}</td><td>{formatPeso(i.iva)}</td><td>{formatPeso(i.neto + i.iva)}</td></tr>)}
          </tbody></table></div>
          {detalle.comprobanteOrigenId && <button className={button} onClick={() => api.get<ComprobanteFiscal>(`/api/facturacion/${detalle.comprobanteOrigenId}`).then(setDetalle).catch(e => setError(e.message))}>Ver factura acreditada</button>}
          {detalle.reemplazaId && <button className={button} onClick={() => api.get<ComprobanteFiscal>(`/api/facturacion/${detalle.reemplazaId}`).then(setDetalle).catch(e => setError(e.message))}>Ver factura reemplazada</button>}
          {relacionados.filter(c => c.comprobanteOrigenId === detalle.id || c.reemplazaId === detalle.id).map(c => <button key={c.id} className={button} onClick={() => setDetalle(c)}>Ver {c.tipo === 3 ? 'NC' : 'reemplazo'} · {c.numeroCompleto || fiscalLabels[c.estado]}</button>)}
        </>}
      </DialogContent>
    </Dialog>
  </section>
}
