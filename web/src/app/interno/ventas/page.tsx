'use client'

import { PdfButton } from '@/components/interno/PdfButton'

import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { Venta } from '@/lib/types'
import { Suspense, useState, useEffect } from 'react'
import { ResultadoRegistroVenta } from '@/components/interno/ResultadoRegistroVenta'
import { useApiQuery } from '@/components/interno/QueryState'
import { formatPeso, formatFecha, addDaysIso } from '@/lib/format'
import { api } from '@/lib/api'
import { downloadRemito } from '@/lib/remitoPdf'
import { estadoEntregaConfig } from '@/lib/entregas'
import { Plus, ArrowRight, Pencil, Package } from 'lucide-react'
import { cn } from '@/lib/utils'
import Link from 'next/link'
import { useListadoPaginado, FiltrosFecha, PaginacionListado } from '@/components/interno/ListadoPaginado'

const estadoConfig = {
  debe: { label: 'DEBE', className: 'bg-red-100 text-red-700' },
  cobrado_parcial: { label: 'PARCIAL', className: 'bg-orange-100 text-orange-700' },
  pagado: { label: 'PAGADO', className: 'bg-green-100 text-green-700' },
}

export default function VentasPage() {
  const { data } = useData()
  const { canManageData, canCrearVenta } = useAuth()
  const [descargando, setDescargando] = useState<string | null>(null)
  const [errorDescarga, setErrorDescarga] = useState('')

  async function descargar(id: string, action: () => Promise<void>) {
    setDescargando(id); setErrorDescarga('')
    try { await action() }
    catch (error) { setErrorDescarga(error instanceof Error ? error.message : 'No se pudo descargar el documento.') }
    finally { setDescargando(null) }
  }

  const pendientes = useApiQuery<{ ventaId: string; nroRemito: string; fechaHecho: string; cliente: string }[]>(canManageData ? '/api/ventas/anulaciones/pendientes' : null)
  const [filtro, setFiltro] = useState('vigente')
  const [anuladas, setAnuladas] = useState<Venta[]>([])
  useEffect(() => {
    if (filtro === 'vigente') return
    api.get<Venta[]>('/api/ventas?comercial=anulada').then(setAnuladas).catch(() => setErrorDescarga('No se pudieron cargar las ventas anuladas.'))
  }, [filtro])
  const sorted = [...(filtro === 'anulada' ? [] : data.ventas), ...(filtro === 'vigente' ? [] : anuladas)].sort((a, b) => b.fechaCreacion.localeCompare(a.fechaCreacion))
  const listado = useListadoPaginado(sorted, item => item.fechaEntrega)

  // Pedidos pendientes that don't have a sale associated
  const pedidosPendientes = data.pedidos.filter(p =>
    p.estado === 'pendiente' && !data.ventas.some(v => v.pedidoId === p.id)
  )

  return (
    <div className="space-y-6">
      <Suspense fallback={null}><ResultadoRegistroVenta /></Suspense>
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold text-[oklch(0.2_0.06_240)]">Ventas</h1>
          <p className="text-sm text-[oklch(0.5_0.04_240)]">{listado.total} {listado.total === 1 ? 'venta' : 'ventas'}</p>
        </div>
        {canCrearVenta && <Link
          href="/interno/ventas/nueva"
          className="flex items-center gap-2 bg-[oklch(0.42_0.14_240)] hover:bg-[oklch(0.52_0.14_240)] text-white text-sm font-semibold px-4 py-2.5 rounded-lg transition-colors"
        >
          <Plus className="w-4 h-4" /> Nueva venta
        </Link>}
      </div>

      {errorDescarga && <p role="alert" className="text-red-700">{errorDescarga}</p>}

      {pendientes.error && <button className="text-amber-800 underline" onClick={pendientes.retry}>Reintentar consulta de anulaciones pendientes</button>}
      {!!pendientes.data?.length && <section className="rounded-xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-950">
        <div className="flex justify-between"><strong>Anulaciones con resolución fiscal pendiente ({pendientes.data.length})</strong><button className="underline" onClick={pendientes.retry}>Actualizar</button></div>
        {pendientes.data.map(p => <Link key={p.ventaId} className="mt-2 block underline" href={'/interno/ventas/' + p.ventaId}>{p.cliente} · {p.nroRemito} · Plazo general hasta el {formatFecha(addDaysIso(p.fechaHecho, 15))}</Link>)}
      </section>}

      {/* Pedidos pendientes section */}
      {canCrearVenta && pedidosPendientes.length > 0 && (
        <div className="bg-amber-50 border border-amber-200 rounded-xl p-4 space-y-3">
          <div className="flex items-center gap-2">
            <Package className="w-5 h-5 text-amber-600" />
            <h2 className="text-sm font-bold text-amber-800">Pedidos pendientes sin venta ({pedidosPendientes.length})</h2>
          </div>
          <div className="grid gap-2">
            {pedidosPendientes.map(pedido => {
              const cliente = data.clientes.find(c => c.id === pedido.clienteId)
              const vendedor = data.vendedores.find(v => v.id === pedido.vendedorId)
              const totalEstimado = pedido.items.reduce((s, i) => s + i.subtotal, 0)
              return (
                <div key={pedido.id} className="flex items-center justify-between bg-white rounded-lg border border-amber-200 px-4 py-3">
                  <div className="flex items-center gap-4">
                    <div>
                      <p className="text-sm font-medium text-[oklch(0.25_0.06_240)]">{cliente?.nombre ?? '—'}</p>
                      <p className="text-xs text-[oklch(0.5_0.04_240)]">{vendedor?.nombre ?? '—'} · {formatFecha(pedido.fecha)} · {pedido.items.length} ítem(s)</p>
                    </div>
                    <span className="text-sm font-semibold tabular-nums text-[oklch(0.35_0.06_240)]">{formatPeso(totalEstimado)}</span>
                  </div>
                  <Link
                    href={`/interno/ventas/nueva?pedidoId=${pedido.id}`}
                    className="flex items-center gap-1.5 text-xs font-semibold text-amber-700 hover:text-amber-900 bg-amber-100 hover:bg-amber-200 px-3 py-1.5 rounded-lg transition-colors"
                  >
                    Crear venta <ArrowRight className="w-3.5 h-3.5" />
                  </Link>
                </div>
              )
            })}
          </div>
        </div>
      )}

      <div className="flex gap-2 flex-wrap">{Object.entries({ vigente: "Vigentes", anulada: "Anuladas", todas: "Todas" }).map(([key, label]) => <button key={key} aria-pressed={filtro === key} onClick={() => { listado.cambiarPagina(1); setFiltro(key) }} className={cn("rounded-lg border px-4 py-2 text-sm", filtro === key ? "bg-slate-800 text-white" : "bg-white")}>{label}</button>)}</div>
      <FiltrosFecha listado={listado} fechaLabel="fecha de entrega" incluirManana />

      <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="bg-[oklch(0.97_0.01_240)] border-b border-[oklch(0.9_0.01_240)]">
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">Fecha</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">Cliente</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">Vendedor</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">N° Remito</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">N° Factura</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">Total</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">Estado</th>
                <th className="text-left py-3 px-4 font-semibold text-[oklch(0.35_0.06_240)]">Entrega</th>
                <th className="py-3 px-4" />
              </tr>
            </thead>
            <tbody>
              {listado.total === 0 ? (
                <tr><td colSpan={9} className="text-center py-12 text-[oklch(0.55_0.04_240)]">Sin ventas para el filtro seleccionado</td></tr>
              ) : listado.items.map(v => {
                const cliente = data.clientes.find(c => c.id === v.clienteId)
                const vendedor = data.vendedores.find(x => x.id === v.vendedorId)
                const cfg = v.anuladaEn ? { label: 'ANULADA', className: 'bg-red-100 text-red-800' } : estadoConfig[v.estado]
                const puedeDescargarRemito = !!v.nroRemito
                return (
                  <tr key={v.id} className={cn('border-b border-[oklch(0.93_0.01_240)] hover:bg-[oklch(0.98_0.005_240)]', v.estado === 'debe' && 'bg-red-50/30')}>
                    <td className="py-3 px-4 text-[oklch(0.45_0.04_240)]">{formatFecha(v.fechaEntrega)}</td>
                    <td className="py-3 px-4 font-medium text-[oklch(0.25_0.06_240)]">{cliente?.nombre ?? '—'}</td>
                    <td className="py-3 px-4 text-[oklch(0.45_0.04_240)]">{vendedor?.nombre ?? '—'}</td>
                    <td className="py-3 px-4 text-[oklch(0.45_0.04_240)]">{v.nroRemito ?? '—'}</td>
                    <td className="py-3 px-4 text-[oklch(0.45_0.04_240)]">{v.nroFactura || '—'}</td>
                    <td className="py-3 px-4 font-semibold tabular-nums">{formatPeso(v.anuladaEn ? v.total : v.total - (v.creditoAplicado ?? 0))}</td>
                    <td className="py-3 px-4">
                      <span className={cn('text-xs font-semibold px-2.5 py-1 rounded-full', cfg.className)}>{cfg.label}</span><small className="block mt-1 whitespace-nowrap">{v.anuladaEn ? "Cobranza cancelada · " + v.estadoAnulacionFiscal : "Vigente · " + (v.estadoFiscal ?? (v.nroFactura ? "Facturada" : "Sin factura"))}</small>
                    </td>
                    <td className="py-3 px-4">
                      <span className={cn('text-xs font-semibold px-2.5 py-1 rounded-full whitespace-nowrap', estadoEntregaConfig[v.estadoEntrega ?? 'pendiente'].className)}>
                        {estadoEntregaConfig[v.estadoEntrega ?? 'pendiente'].label}
                      </span>
                    </td>
                    <td className="py-3 px-4">
                      <div className="flex items-center gap-3">
                        <PdfButton
                          onClick={() => descargar(v.id + '-factura', () => api.download(`/api/ventas/${v.id}/factura/pdf`, `FC-A-${v.nroFactura}.pdf`))}
                          disabled={descargando !== null || !v.emitirFactura || !v.nroFactura}
                          title={v.emitirFactura && v.nroFactura ? 'Descargar factura' : 'Sin factura emitida disponible'}
                        >{descargando === v.id + '-factura' ? 'Descargando…' : 'Factura PDF'}</PdfButton>
                        <PdfButton onClick={() => descargar(v.id + '-remito', () => downloadRemito(v))}
                          disabled={descargando !== null || !puedeDescargarRemito}
                          title={puedeDescargarRemito ? 'Descargar remito' : 'Sin N° de remito asignado'}
                        >{descargando === v.id + '-remito' ? 'Descargando…' : 'Remito PDF'}</PdfButton>
                        <Link
                          href={`/interno/ventas/${v.id}`}
                          className="text-[oklch(0.55_0.04_240)] hover:text-[oklch(0.42_0.14_240)] transition-colors"
                          title={!v.anuladaEn && canManageData ? "Editar venta" : "Ver venta"}
                        >
                          <Pencil className="w-4 h-4" />
                        </Link>
                      </div>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
        <PaginacionListado listado={listado} />
      </div>
    </div>
  )
}
