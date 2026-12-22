'use client'
import { useState } from 'react'
import { useParams, useRouter, useSearchParams } from 'next/navigation'
import Link from 'next/link'
import { useData } from '@/contexts/DataContext'
import { WorkPage } from './WorkPage'
import { QueryState, useApiQuery } from './QueryState'
import { PdfButton } from './PdfButton'
import { FacturaResumen } from './FacturaEditor'
import { ComprobanteFiscal, fiscalLabels } from '@/lib/facturacion'
import { formatFecha, formatPeso } from '@/lib/format'
import { safeReturn } from '@/lib/workNavigation'
import { api } from '@/lib/api'
type Evento = { id: string; tipo: string; fecha: string; registro: string; estado: string; referencia?: string; importe?: number }
type Detalle = { evento: Evento; detalle: ComprobanteFiscal & { pagoId?: string; datos?:import('@/lib/deudas').Datos; responsable?: string; deudaCancelada?: number; liberado?: number; receptorNombre?: string; confirmadorNombre?: string; anuladorNombre?: string; motivoAnulacion?: string; usuario?: string; observaciones?: string; fechaEntrega?: string; estadoEntrega?: string; medioEnvio?: string; repartidor?: string; nroRemito?: string; nroFactura?: string; formaPago?: string;
  items?: { descripcion: string; cantidad: number; unidad?: string; precio: number; subtotal: number }[]; imputaciones?: { revertidaEn?: string; ventaId?: string; nroRemito?: string; monto: number }[] };
  relacionados: Evento[]; adjuntos: { id: string; nombre: string; contentType: string }[] }
const labels: Record<string, string> = { correccion_pago: 'Corrección de pago', deuda: 'Registro de deuda', anulacion_venta: 'Venta anulada', recepcion: 'Recepción de pago', confirmacion: 'Ingreso confirmado', anulacion_recepcion: 'Recepción anulada', aplicacion_saldo: 'Aplicación de saldo a favor', pedido: 'Pedido', venta: 'Venta', preparacion: 'Listo para entrega', entrega: 'Entrega realizada', comprobante: 'Comprobante fiscal', pago: 'Pago recibido' }

function DetalleEvento({ clienteId, evento, desde, hasta, onSelect }: { clienteId: string; evento: Pick<Evento, 'id' | 'tipo'>; desde: string; hasta: string; onSelect: (e: Evento) => void }) {
  const query = useApiQuery<Detalle>(`/api/trazabilidad/${clienteId}/${evento.tipo}/${evento.id}`)
  const { getAdjuntoContenido } = useData()
  const [error, setError] = useState('')
  async function download(id: string) {
    setError('')
    try {
      const file = await getAdjuntoContenido(id)
      const blob = new Blob([Uint8Array.from(atob(file.contenidoBase64), c => c.charCodeAt(0))], { type: file.contentType })
      const url = URL.createObjectURL(blob); const a = document.createElement('a'); a.href = url; a.download = file.nombre; a.click(); setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch { setError('No se pudo descargar el archivo. Intentá nuevamente.') }
  }
  const d = query.data?.detalle
  const actual = query.data?.evento
  return <QueryState loading={query.loading} error={query.error} retry={query.retry}>{d && <div className="space-y-4 text-sm">
    <p>{formatFecha(actual?.fecha || '')} · {fiscalLabels[(actual?.estado || '')] || (actual?.estado || '').replaceAll('_', ' ')}</p>
    {d.pagoId && <Link href={'/interno/cobranzas/pagos/' + d.pagoId} className="text-blue-800 underline">Ver pago y comprobantes</Link>}
    <p className="text-slate-500">Registrado: {new Date((actual?.registro || '')).toLocaleString('es-AR', { timeZone: 'America/Argentina/Buenos_Aires' })}</p>
    {evento.tipo === 'comprobante' ? <><FacturaResumen comprobante={d} />{d.motivo && <p>Motivo: {d.motivo}</p>}{d.efectoComercial && <p>Efecto: {d.efectoComercial.replaceAll('_', ' ')}</p>}{d.pdfDisponible && <PdfButton onClick={() => { setError(''); api.download(`/api/facturacion/${evento.id}/pdf`, `${d.numeroCompleto || 'Comprobante'}.pdf`).catch(() => setError('No se pudo descargar el PDF.')) }} />}</> : <>
      {evento.tipo === "anulacion_venta" && <><p>{d.responsable} · {d.motivo}</p><p>Deuda cancelada {formatPeso(d.deudaCancelada ?? 0)} · Saldo liberado {formatPeso(d.liberado ?? 0)}</p><Link className="underline" href={"/interno/ventas/" + evento.id}>Consultar anulación</Link></>}
      {d.receptorNombre && <p>Recibido por: {d.receptorNombre}</p>}{d.confirmadorNombre && <p>Confirmado por: {d.confirmadorNombre}</p>}{d.anuladorNombre && <p>Anulado por: {d.anuladorNombre} · {d.motivoAnulacion}</p>}{d.usuario && <p>Aplicado por: {d.usuario}</p>}
      {d.fechaEntrega && <p>Entrega pactada: {formatFecha(d.fechaEntrega)}</p>}
      {d.estadoEntrega && <p>Estado actual de entrega: {d.estadoEntrega} · {d.medioEnvio} {d.repartidor && `· ${d.repartidor}`}</p>}
      {d.nroRemito && <p>Remito: {d.nroRemito}</p>}{d.nroFactura && <p>Factura: {d.nroFactura}</p>}
      {d.observaciones && <p className="whitespace-pre-wrap">{d.observaciones}</p>}
      {d.items?.map((i, n) => <div key={n} className="flex justify-between gap-3 border-b py-2"><span>{i.cantidad} {i.unidad} × {i.descripcion}</span><span>{formatPeso(i.subtotal)}</span></div>)}
      {d.formaPago && <p>Medio de pago: {d.formaPago}</p>}
      {d.datos && <div><p>Operación {formatFecha(d.datos.fechaOperacion)} · {formatPeso(d.datos.total)} · {d.datos.motivo}</p>{d.datos.historicos.map((p,k)=><p key={k}>Pago histórico · {formatFecha(p.fecha)} · {p.formaPago} · {formatPeso(p.monto)}</p>)}</div>}
      {d.imputaciones && <div><h3 className="font-semibold">Distribución del pago</h3>{d.imputaciones.map((i, n) => <p key={n} className="py-1">{i.ventaId ? <Link className="text-blue-700 underline" href={`/interno/ventas/${i.ventaId}`}>Venta · Remito {i.nroRemito || 'sin número'}</Link> : 'Compromiso'}: {formatPeso(i.monto)} {i.revertidaEn && "· Imputación revertida"}</p>)}</div>}
    </>}
    {!!query.data?.adjuntos.length && <div><h3 className="font-semibold">Documentos adjuntos</h3>{query.data.adjuntos.map(a => <button key={a.id} onClick={() => download(a.id)} className="block py-2 text-blue-700 underline">{a.nombre}</button>)}</div>}
    {error && <p role="alert" className="text-red-700">{error}</p>}
    {!!query.data?.relacionados.length && <div><h3 className="font-semibold">Operaciones relacionadas</h3>{query.data.relacionados.map(e => <button key={e.tipo + e.id} onClick={() => onSelect(e)} className="block py-2 text-left text-blue-700 underline">{formatFecha(e.fecha)} · {labels[e.tipo]} {e.referencia && `· ${e.referencia}`} {e.fecha < desde || e.fecha > hasta ? '(fuera del período)' : ''}</button>)}</div>}
    {evento.tipo === 'venta' && <Link className="inline-block text-blue-700 underline" href={`/interno/ventas/${evento.id}`}>Abrir venta</Link>}
  </div>}</QueryState>
}


export default function TrazabilidadDetailPage() {
  const { clienteId, tipo, id } = useParams<{ clienteId: string; tipo: string; id: string }>(); const router = useRouter(); const params = useSearchParams()
  const retorno = safeReturn(params.get('returnTo'), '/interno/trazabilidad?clienteId=' + clienteId)
  const filtros = new URL(retorno, 'https://local.invalid').searchParams
  return <WorkPage title={labels[tipo] || 'Detalle de operación'} fallback={'/interno/trazabilidad?clienteId=' + clienteId}>
    <DetalleEvento key={tipo + id} clienteId={clienteId} evento={{ tipo, id }} desde={filtros.get('fechaDesde') || ''} hasta={filtros.get('fechaHasta') || '9999-12-31'} onSelect={e => router.push('/interno/trazabilidad/' + clienteId + '/' + e.tipo + '/' + e.id + '?returnTo=' + encodeURIComponent(retorno))} />
  </WorkPage>
}
