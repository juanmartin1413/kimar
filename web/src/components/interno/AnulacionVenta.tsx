'use client'

import Link from 'next/link'
import { useEffect, useState } from 'react'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { api } from '@/lib/api'
import { formatFecha, formatPesoFiscal, addDaysIso } from '@/lib/format'
import { Venta } from '@/lib/types'
import { QueryState, useApiQuery } from './QueryState'
import { AdjuntosVenta } from './AdjuntosVenta'
import { AdjuntosPago } from './AdjuntosPago'
import { ComprobantesFiscales } from './ComprobantesFiscales'

export type Linea = { productoId: string; calidadId?: string; nombre: string; unidad: string; cantidad: number; reingresado: number; perdido: number; pendiente: number }
type Revision = { version: string; hoy: string; motivos: string[]; liberado: number; deudaCancelada: number; comisionLiquidada: number; accionFiscal: string; totalNc: number; lineas: Linea[] }
type Destino = { productoId: string; calidadId?: string; reingresa: number; perdida: number }
type Detalle = { responsable: string; motivo: string; observaciones: string; fechaHecho: string; operacionId: string; anuladaEn: string; liberado: number; deudaCancelada: number; fiscal: string; ncExterna?: string; historica: boolean; lineas: Linea[]
  historial: { fecha: string; nota: string; destinos: Destino[] }[]
  pagos: { pagoId: string; monto: number; revertidaEn?: string }[] }

const campo = 'block w-full mt-1 rounded-lg border border-slate-300 p-2 bg-white disabled:bg-slate-50'
const boton = 'rounded-lg border px-4 py-2 font-medium bg-white hover:bg-slate-50 disabled:opacity-50'
const peligro = 'rounded-lg bg-red-700 px-4 py-2 text-white font-semibold hover:bg-red-800 disabled:opacity-50'
const mensaje = (e: unknown) => e instanceof Error ? e.message : 'No se pudo completar la operación.'

export function AnularVenta({ venta, bloqueada, alAbrir }: { venta: Venta; bloqueada: boolean; alAbrir: (valor: boolean) => void }) {
  const [abierta, abrir] = useState(false)
  const [revision, setRevision] = useState<Revision>()
  const [error, setError] = useState('')
  useEffect(() => {
    if (new URLSearchParams(location.search).has('anular')) { abrir(true); alAbrir(true) }
  }, [alAbrir])
  useEffect(() => {
    if (!abierta) return
    let vigente = true
    api.post<Revision>('/api/ventas/' + venta.id + '/anulacion/preview')
      .then(r => { if (vigente) setRevision(r) }).catch(e => { if (vigente) setError(mensaje(e)) })
    return () => { vigente = false }
  }, [abierta, venta.id])
  function cerrar() { abrir(false); alAbrir(false); setRevision(undefined); setError('') }
  if (!abierta) return <button type="button" className="rounded-lg border border-red-200 bg-white px-4 py-2 text-sm font-semibold text-red-700" disabled={bloqueada} title={bloqueada ? "Guardá o descartá los cambios antes de anular." : undefined} onClick={() => { abrir(true); alAbrir(true) }}>Anular venta</button>
  return <section className="rounded-xl border border-red-200 bg-white p-5 space-y-4">
    <h2 className="text-xl font-semibold text-red-800">Anular venta · {venta.nroRemito}</h2>
    <QueryState loading={!revision} error={error} />
    {revision ? <Formulario venta={venta} revision={revision} lineas={revision.lineas} cerrar={cerrar} /> : <button className={boton} onClick={cerrar}>Cerrar</button>}
  </section>
}

function Formulario({ venta, revision: r, lineas, cerrar }: { venta: Venta; revision?: Revision; lineas: Linea[]; cerrar: () => void }) {
  const [operacionId] = useState(() => crypto.randomUUID())
  const [motivo, setMotivo] = useState('')
  const [nota, setNota] = useState('')
  const [fecha, setFecha] = useState(r?.hoy ?? '')
  const [externa, setExterna] = useState('')
  const [destinos, setDestinos] = useState<Destino[]>(() => lineas.map(l => ({ productoId: l.productoId, calidadId: l.calidadId, reingresa: 0, perdida: 0 })))
  const [confirmar, setConfirmar] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function guardar() {
    if (busy) return
    setBusy(true); setError('')
    try {
      await api.post('/api/ventas/' + venta.id + '/anulacion' + (r ? '' : '/devoluciones'),
        r ? { operacionId, version: r.version, motivo, observaciones: nota, fechaHecho: fecha, ncExterna: externa, destinos } : { operacionId, nota, destinos })
      window.location.replace('/interno/ventas/' + venta.id)
    } catch (e) { setError(mensaje(e)); setBusy(false) }
  }
  return <form className="space-y-4 text-sm" onSubmit={e => { e.preventDefault(); if (!confirmar) setConfirmar(true); else void guardar() }}>
    {r && <div className="space-y-2 rounded-lg bg-slate-50 p-4">
      <p className="font-semibold">{venta.clienteNombre} · {formatPesoFiscal(venta.total)} · Entrega {venta.estadoEntrega}</p>
      <p>Deuda a cancelar <strong>{formatPesoFiscal(r.deudaCancelada)}</strong> · Saldo a favor a liberar <strong>{formatPesoFiscal(r.liberado)}</strong></p>
      <p>La comisión queda en cero. Ajuste por lo liquidado <strong>{formatPesoFiscal(-r.comisionLiquidada)}</strong></p>
      <p>{venta.nroFactura && 'Factura ' + venta.nroFactura + ' · '}{r.accionFiscal} {r.totalNc > 0 && formatPesoFiscal(r.totalNc)}</p>
      <p>Se detendrá la entrega. El dinero recibido seguirá registrado y disponible para aplicar.</p>
    </div>}
    <fieldset disabled={confirmar || busy} className="space-y-4">
      {r && <div className="grid gap-3 sm:grid-cols-2">
        <label>Motivo<select required className={campo} value={motivo} onChange={e => setMotivo(e.target.value)}><option value="">Seleccionar motivo</option>{r.motivos.map(m => <option key={m}>{m}</option>)}</select></label>
        <label>Fecha del hecho<input required type="date" className={campo} max={r.hoy} value={fecha} onChange={e => setFecha(e.target.value)} /></label>
        {r.accionFiscal === 'Documentar NC externa' && <label>Referencia de la NC externa<input className={campo} value={externa} onChange={e => setExterna(e.target.value)} required maxLength={150} /></label>}
        {fecha && r.totalNc > 0 && <p>Plazo general para la NC hasta el {formatFecha(addDaysIso(fecha, 15))}</p>}
      </div>}
      <label className="block">Observaciones<textarea required className={campo} maxLength={500} value={nota} onChange={e => setNota(e.target.value)} placeholder="Detallá el motivo y la situación de la mercadería" /></label>
      <h3 className="font-semibold">Destino de la mercadería</h3>
      <p>Ingresá solo lo que está disponible y apto para vender. El resto quedará pendiente hasta que se recupere o se registre la pérdida.</p>
      <div className="divide-y">{lineas.map((l, i) => {
        const d = destinos[i]
        const pendiente = Math.round((l.pendiente - d.reingresa - d.perdida) * 100) / 100
        return <div key={i} className="grid grid-cols-2 items-center gap-3 py-3 sm:grid-cols-4">
          <strong>{l.nombre} · {l.pendiente} {l.unidad}</strong>
          {(['reingresa', 'perdida'] as const).map(k => <label key={k}>{k === 'reingresa' ? 'Reingresa' : 'Pérdida'}
            <input type="number" className={campo} required step="0.01" min="0" max={l.pendiente} defaultValue={0} onChange={e => setDestinos(destinos.map((x, j) => j === i ? { ...x, [k]: Number(e.target.value) } : x))} /></label>)}
          <span className={pendiente < 0 ? 'text-red-700' : ''}>Pendiente {pendiente} {l.unidad}</span>
        </div>
      })}</div>
      <label className="flex items-start gap-2"><input type="checkbox" required />Verifiqué las cantidades y las devoluciones ya registradas.</label>
    </fieldset>
    {confirmar && <p className="rounded-lg bg-amber-50 p-3 font-semibold text-amber-900">{r ? 'La venta quedará anulada de inmediato, incluso si la NC sigue pendiente. Esta acción es irreversible.' : 'Se registrarán los destinos indicados y se actualizará el stock.'}</p>}
    {error && <p role="alert" className="text-red-700">{error} <button type="button" className="underline" onClick={() => window.location.reload()}>Actualizar venta</button></p>}
    <div className="flex flex-wrap justify-end gap-2">
      <button type="button" disabled={busy} className={boton} onClick={cerrar}>Cancelar</button>
      {confirmar && <button type="button" disabled={busy} className={boton} onClick={() => setConfirmar(false)}>Volver</button>}
      <button disabled={busy || !nota.trim() || destinos.some((d,i) => Math.round((d.reingresa + d.perdida) * 100) > Math.round(lineas[i].pendiente * 100))} className={confirmar && r ? peligro : boton}>{busy ? 'Guardando…' : !confirmar ? 'Revisar' : r ? 'Confirmar anulación' : 'Registrar devolución'}</button>
    </div>
  </form>
}

export function VentaHistorica({ id }: { id: string }) {
  const { canManageData, isEncargado, isAdmin } = useAuth()
  const { refresh } = useData()
  const venta = useApiQuery<Venta>('/api/ventas/' + id)
  const q = useApiQuery<Detalle>(venta.data?.anuladaEn && !isEncargado ? '/api/ventas/' + id + '/anulacion' : null)
  const [resolver, setResolver] = useState(false)
  const [error, setError] = useState('')
  const v = venta.data, a = q.data
  if (!v) return <QueryState {...venta} />
  if (!v.anuladaEn) return <button className={boton} onClick={refresh}>Actualizar ventas</button>
  return <main className="space-y-5">
    <Link href="/interno/ventas" className="text-sm underline">Volver a ventas</Link>
    <section className="rounded-xl border border-red-200 bg-red-50 p-5">
      <h1 className="text-2xl font-bold text-red-900">Venta anulada · {v.nroRemito}</h1>
      <p>{v.clienteNombre} · {v.vendedorNombre} · {new Date(v.anuladaEn).toLocaleString('es-AR')}</p>
      <p>Importe original {formatPesoFiscal(v.total)} · Deuda actual $0 · Entrega {v.estadoEntrega}</p>
      <p>{v.observaciones}</p>
      {v.fechaEntregado && <p>Entregada el {new Date(v.fechaEntregado).toLocaleString("es-AR")} · {v.repartidorNombre || v.medioEnvio}</p>}
      {v.items.map(i => <p key={i.id}>{i.descripcion} · {i.cantidad} × {formatPesoFiscal(i.precioUnitario)}</p>)}
    </section>
    <QueryState {...q} />
    {a && <>
      <section className="space-y-3 rounded-xl border bg-white p-5 text-sm">
        <h2 className="text-lg font-semibold">{a.motivo} · {a.responsable}</h2>
        <p>{formatFecha(a.fechaHecho)} · {a.observaciones}</p>
        <p>Deuda cancelada {formatPesoFiscal(a.deudaCancelada)} · Saldo liberado {formatPesoFiscal(a.liberado)}</p>
        {a.pagos.map((p,i) => <p key={i}>Pago {p.pagoId} · {formatPesoFiscal(p.monto)} · {p.revertidaEn ? 'Imputación revertida' : 'Revisar imputación histórica'}</p>)}
        <p className="font-semibold">{v.nroFactura} · {a.fiscal} {a.ncExterna || ""} <button className="underline" onClick={q.retry}>Actualizar estado</button></p>
        <div className="flex flex-wrap gap-2">
          <button className={boton} onClick={() => api.download('/api/ventas/' + id + '/anulacion/pdf', 'AV-' + a.operacionId + '.pdf').catch(e => setError(mensaje(e)))}>Descargar constancia</button>
          {canManageData && <><Link className={boton} href={'/interno/ventas/nueva?copiar=' + id}>Copiar venta</Link>
          {isAdmin && v.pedidoId && <Link className={boton} href={'/interno/pedidos/nuevo?copiar=' + v.pedidoId}>Copiar pedido</Link>}</>}
        </div>
        {error && <p role="alert">{error}</p>}
      </section>
      <section className="space-y-3 rounded-xl border bg-white p-5 text-sm">
        <h2 className="text-lg font-semibold">Mercadería e historial</h2>
        {a.lineas.map((l,i) => <p key={i}>{l.nombre} ({l.unidad}) · Reingresó {l.reingresado} · Pérdida {l.perdido} · Pendiente {l.pendiente}</p>)}
        {a.historial.map((h,i) => <details key={i}><summary>{new Date(h.fecha).toLocaleString('es-AR')} · {h.nota}</summary>
          {h.destinos.map((d,j) => <p key={j}>{a.lineas.find(l => l.productoId === d.productoId && l.calidadId === d.calidadId)?.nombre} · Reingreso {d.reingresa} · Pérdida {d.perdida}</p>)}
        </details>)}
        {canManageData && a.lineas.some(l => l.pendiente > 0) && (resolver ? <Formulario venta={v} lineas={a.lineas} cerrar={() => setResolver(false)} /> : <button className={boton} onClick={() => setResolver(true)}>Registrar devolución o pérdida</button>)}
      </section>
      {canManageData && <><AdjuntosVenta ventaId={id} lectura /><AdjuntosPago pagoId={id} anulacion /><ComprobantesFiscales ventaId={id} onFiscalChange={q.retry} /></>}
    </>}
  </main>
}
