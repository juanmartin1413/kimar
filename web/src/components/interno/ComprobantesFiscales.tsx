'use client'

import { useCallback, useEffect, useRef, useState } from 'react'
import Link from 'next/link'
import { useRouter, useSearchParams } from 'next/navigation'
import { PdfButton } from './PdfButton'
import { BotonCorreo, EstadoCorreo, EnviosComprobante, type ResumenEnvio } from './EnviosComprobante'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { notificar } from '@/lib/notificaciones'
import { api } from '@/lib/api'
import { formatPesoFiscal, formatFecha, today, addDaysIso } from '@/lib/format'
import { ComprobanteFiscal, FiscalConfig, fiscalLabels, fiscalStatusClass } from '@/lib/facturacion'
import { workHref } from '@/lib/workNavigation'
import { useListState, useListScroll } from './useListState'


const button = 'inline-flex items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-100 disabled:opacity-50 disabled:cursor-not-allowed transition-colors'
const primary = 'inline-flex items-center justify-center rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white shadow-sm hover:bg-blue-800 disabled:opacity-50 disabled:cursor-not-allowed'
const creditButton = 'rounded-lg border border-amber-300 bg-amber-100 px-4 py-2 text-sm font-semibold text-amber-900 hover:bg-amber-200 disabled:opacity-50'
export function ComprobantesFiscales({ ventaId, onFiscalChange, cambiosSinGuardar = false }: { ventaId?: string; onFiscalChange?: () => void; cambiosSinGuardar?: boolean }) {
  const { canManageData } = useAuth()
  const router = useRouter(); const params = useSearchParams(); useListScroll()
  const { refresh, data } = useData()
  const [items, setItems] = useState<ComprobanteFiscal[]>([])
  const [envios, setEnvios] = useState<Record<string, ResumenEnvio>>({})
  const [correoAbierto, setCorreoAbierto] = useState<string | null>(null)
  const [relacionados, setRelacionados] = useState<ComprobanteFiscal[]>([])
  const [conDeuda,setConDeuda] = useState<string[]>([])
  const [filtros, setFiltros] = useState(() => ({ fechaDesde: params.get('fechaDesde') ?? addDaysIso(today(), -6), fechaHasta: params.get('fechaHasta') ?? today(), clienteId: params.get('clienteId') || '', numero: params.get('numero') || '', origen: params.get('origen') || '', receptor: params.get('receptor') || '' }))
  const [aplicados, setAplicados] = useState(filtros)
  function applyFilters(values: typeof filtros) {
    setAplicados(values)
    if (!ventaId) { const url = new URL(window.location.href); Object.entries(values).forEach(([key, value]) => url.searchParams.set(key, value)); window.history.replaceState(null, '', url.pathname + url.search) }
  }
  const requestId = useRef(0)
  const [config, setConfig] = useState<FiscalConfig | null>(null)
  const [total, setTotal] = useState(0)
  const [paginaText, setPaginaText] = useListState('pagina', '1')
  const pagina = Math.max(1, Number(paginaText) || 1)
  function setPagina(next: number | ((value: number) => number)) { setPaginaText(String(typeof next === 'function' ? next(pagina) : next)) }
  const [estado, setEstado] = useListState('estado')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [loading, setLoading] = useState(true)
  const load = useCallback(async () => {
    const current = ++requestId.current
    const query = new URLSearchParams({ pagina: String(pagina) })
    if (ventaId) query.set('ventaId', ventaId)
    else {
      Object.entries(aplicados).forEach(([key, value]) => { if (value.trim()) query.set(key, value.trim()) })
      if (!aplicados.fechaDesde && !aplicados.fechaHasta) query.set('todasFechas', 'true')
    }
    if (estado) query.set('estado', estado)
    const result = await api.get<{ conDeuda?: string[]; items: ComprobanteFiscal[]; total: number; relacionados: ComprobanteFiscal[]; envios: Record<string, ResumenEnvio> }>(`/api/facturacion?${query}`)
    if (current !== requestId.current) return
    setConDeuda(result.conDeuda??[]); setItems(result.items); setEnvios(result.envios ?? {}); setRelacionados(result.relacionados); setTotal(result.total); setLoading(false)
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
  function open(c: ComprobanteFiscal, action: 'nc' | 'corregir' | 'reemplazar') {
    if (cambiosSinGuardar) { setError('Guardá los cambios de la venta antes de continuar con la operación fiscal.'); return }
    router.push(workHref(c.origen === 'libre' && action !== 'nc' ? `/interno/facturacion/nueva?comprobanteId=${c.id}&accion=${action}` : `/interno/facturacion/${c.id}/${action === 'nc' ? 'nota-credito' : action}`))
  }
  async function run(fn: () => Promise<unknown>, message: string) {
    setBusy(true); setError('')
    try { await fn(); notificar(message); await load(); refresh(); onFiscalChange?.() }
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
      setError(''); setPagina(1); applyFilters({ ...filtros })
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
        setFiltros(defaults); applyFilters(defaults); setEstado(''); setPagina(1)
      }}>Últimos 7 días</button></div>
      <p className="text-xs text-slate-500">Fechas de emisión, inclusive. Para consultar todo el historial, dejá ambas fechas vacías.</p>
      {!loading && <p className="text-sm text-slate-600">{total} comprobantes encontrados</p>}
    </form>}
    {loading ? <p>Cargando comprobantes…</p> : !items.length ? (error ? null : <p className="text-gray-500">Sin comprobantes fiscales.</p>) : items.map(c => {
      const nc = relacionados.find(n => n.comprobanteOrigenId === c.id && n.estado === 'autorizado') ?? relacionados.find(n => n.comprobanteOrigenId === c.id)
      const old = c.estado !== 'cancelado' && c.estado !== 'autorizado' && Date.now() - Date.parse(c.fechaCreacion) > 3600000
      const verificar = c.numero != null && !c.cae
      return <article key={c.id} className={`rounded-xl border p-4 space-y-3 ${old ? 'border-amber-400 bg-amber-50' : 'bg-white border-gray-200'}`}>
        <div className="flex flex-wrap justify-between gap-2">
          <div><p className="font-bold">{c.tipo === 3 ? 'NC' : 'FC'} A · {c.numeroCompleto || 'Sin número autorizado'}</p>
            <p className="text-xs font-semibold text-slate-500">{c.origen === 'libre' ? 'Factura libre' : 'Asociada a venta'}</p>
            <p className="text-sm">{c.datos.receptor.razonSocial} · {formatFecha(c.fecha)} · {formatPesoFiscal(c.total)}</p></div>
          <div className="flex flex-wrap items-start gap-2">
            {c.estado === 'autorizado' && <EstadoCorreo resumen={envios[c.id]} />}
            <span className={`rounded-full px-3 py-1 text-xs font-semibold ${fiscalStatusClass(c.estado, nc?.estado === 'autorizado')}`}>{nc?.estado === 'autorizado' ? 'Acreditada totalmente' : fiscalLabels[c.estado] || c.estado}</span>
          </div>
        </div>
        {c.estado !== 'autorizado' && (c.ultimoError || old) && <details className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-900">
          <summary className="cursor-pointer font-medium">{['rechazado', 'requiere_atencion'].includes(c.estado) ? 'Revisar motivo' : 'Información de la emisión pendiente'}</summary>
          {c.ultimoError && <p className="mt-2">{c.ultimoError}</p>}
          {c.proximoIntento && <p className="mt-2">Próximo intento: {new Date(c.proximoIntento).toLocaleString('es-AR')}</p>}
          {old && <p className="mt-2">Pendiente hace más de una hora. {c.proximoIntento ? 'Los reintentos siguen activos.' : 'Requiere revisión.'}</p>}
        </details>}
        {c.errorPdf && <p className="text-sm text-amber-800">El comprobante está autorizado. El PDF todavía no está disponible.</p>}
        <div className="flex flex-wrap gap-2">
          <button className={button} onClick={() => router.push(workHref('/interno/facturacion/' + c.id))}>Ver detalle</button>
          {c.pdfDisponible && <PdfButton disabled={busy} onClick={() => run(() => api.download(`/api/facturacion/${c.id}/pdf`, `${c.tipo === 3 ? 'NC' : 'FC'}-A-${c.numeroCompleto}.pdf`), 'PDF descargado')}>Descargar PDF</PdfButton>}
          {c.estado === 'autorizado' && c.pdfDisponible && <BotonCorreo tipo={c.tipo} abierto={correoAbierto === c.id}
            onClick={() => setCorreoAbierto(correoAbierto === c.id ? null : c.id)} />}
          {c.estado !== 'cancelado' && c.estado !== 'rechazado' && c.estado !== 'en_proceso' && (c.estado !== 'autorizado' || !c.pdfDisponible || c.errorPdf) && <button disabled={busy} className={button} onClick={() => run(
            () => api.post(`/api/facturacion/${c.id}/${verificar ? 'verificar' : 'reintentar'}`),
            verificar ? 'Verificación solicitada a ARCA.' : 'Reintento solicitado. El proceso continuará en segundo plano.'
          )}>{verificar ? 'Verificar emisión' : c.estado === 'autorizado' ? 'Regenerar PDF' : 'Reintentar ahora'}</button>}
          {['rechazado', 'requiere_atencion'].includes(c.estado) && !c.numero && <button className={button} onClick={() => open(c, 'corregir')}>Corregir y confirmar</button>}
          {canManageData && c.origen==='libre' && c.tipo===1 && c.estado==='autorizado' && c.ambiente==='production' && !nc && <button className={button} onClick={()=>router.push(workHref('/interno/cobranzas/deuda?facturaId='+c.id))}>{conDeuda.includes(c.id)?'Ver cobranza':'Generar deuda'}</button>}
          {canManageData && c.tipo === 1 && c.estado === 'autorizado' && !nc && <button disabled={busy} className={creditButton} onClick={() => open(c, 'nc')}>Emitir NC total</button>}
          {canManageData && c.tipo === 1 && nc?.estado === 'autorizado' && nc.efectoComercial === 'correccion_fiscal' && !relacionados.some(r => r.reemplazaId === c.id) && <button disabled={busy} className={primary} onClick={() => open(c, 'reemplazar')}>Emitir factura de reemplazo</button>}
          {!ventaId && c.ventaId && <Link className={button} href={`/interno/ventas/${c.ventaId}`}>Ver venta</Link>}
        </div>
        {correoAbierto === c.id && <EnviosComprobante c={c} enFila={() => {
          setCorreoAbierto(null)
          load().catch(e => setError(e.message))
        }} />}
      </article>
    })}
    {total > 50 && <div className="flex items-center gap-3"><button className={button} disabled={pagina === 1} onClick={() => setPagina(p => p - 1)}>Anterior</button><span>Página {pagina}</span><button className={button} disabled={pagina * 50 >= total} onClick={() => setPagina(p => p + 1)}>Siguiente</button></div>}
  </section>
}
