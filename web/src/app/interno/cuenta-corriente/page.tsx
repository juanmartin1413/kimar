'use client'

import Link from 'next/link'
import { PdfButton } from '@/components/interno/PdfButton'

import { useState } from 'react'
import { useAuth } from '@/contexts/AuthContext'
import { QueryState, useApiQuery } from '@/components/interno/QueryState'
import { useData } from '@/contexts/DataContext'
import { Cliente, Venta } from '@/lib/types'
import { formatPesoFiscal as formatPeso, formatFecha } from '@/lib/format'
import { saldoVenta, saldoCliente, ventasConSaldo } from '@/lib/cuentaCorriente'
import { downloadEstadoCuenta } from '@/lib/estadoCuentaPdf'
import { cn } from '@/lib/utils'
import { ChevronDown, ChevronRight } from 'lucide-react'

type EstadoBadge = 'debe' | 'cobrado_parcial' | 'pagado'

const estadoConfig: Record<EstadoBadge, { label: string; className: string }> = {
  debe: { label: 'DEBE', className: 'bg-red-100 text-red-700' },
  cobrado_parcial: { label: 'PARCIAL', className: 'bg-orange-100 text-orange-700' },
  pagado: { label: 'PAGADO', className: 'bg-green-100 text-green-700' },
}

function VentaRow({ venta }: { venta: Venta }) {
  const [expanded, setExpanded] = useState(false)
  const cfg = estadoConfig[venta.estado]

  return (
    <>
      <tr
        className={cn(
          'border-b border-[oklch(0.93_0.01_240)] cursor-pointer hover:bg-[oklch(0.98_0.005_240)] transition-colors',
          venta.estado === 'debe' && 'bg-red-50/40',
          venta.estado === 'cobrado_parcial' && 'bg-orange-50/40',
        )}
        onClick={() => setExpanded(!expanded)}
      >
        <td className="py-3 px-4">
          <div className="flex items-center gap-2">
            {expanded ? <ChevronDown className="w-4 h-4 text-[oklch(0.5_0.04_240)]" /> : <ChevronRight className="w-4 h-4 text-[oklch(0.5_0.04_240)]" />}
            <span className="text-sm text-[oklch(0.45_0.04_240)]">{formatFecha(venta.fechaEntrega)}</span>
          </div>
        </td>
        <td className="py-3 px-4 text-sm text-[oklch(0.45_0.04_240)]">{venta.nroRemito ?? '—'}</td>
        <td className="py-3 px-4 text-sm text-[oklch(0.45_0.04_240)]">{venta.nroFactura ?? '—'}</td>
        <td className="py-3 px-4 font-semibold text-[oklch(0.25_0.06_240)] tabular-nums">{formatPeso(saldoVenta(venta))}</td>
        <td className="py-3 px-4">
          <span className={cn('text-xs font-semibold px-2.5 py-1 rounded-full', cfg.className)}>{cfg.label}</span>
        </td>
        <td className="py-3 px-4 text-sm text-[oklch(0.5_0.04_240)]">{venta.observaciones ?? '—'}</td>
      </tr>
      {expanded && (
        <tr className="bg-[oklch(0.97_0.01_240)]">
          <td colSpan={6} className="px-8 py-3">
            <div className="text-xs text-[oklch(0.35_0.06_240)] space-y-1">
              <p className="font-semibold mb-2">Ítems:</p>
              {venta.items.map(item => (
                <div key={item.id} className="flex justify-between">
                  <span>{item.cantidad} kg × {item.descripcion}</span>
                  <span className="tabular-nums">{formatPeso(item.precioUnitario)}/kg = {formatPeso(item.subtotal)}</span>
                </div>
              ))}
              {venta.cobranzas.length > 0 && (
                <>
                  <p className="font-semibold mt-3 mb-1">Compromisos y pagos:</p>
                  {venta.cobranzas.map(c => (
                    <div key={c.id} className="flex justify-between">
                      <span>{formatFecha(c.fecha)} — {c.formaPago ? `${c.formaPago} — ` : ''}{estadoConfig[c.estado as EstadoBadge]?.label ?? c.estado}</span>
                      <span className="tabular-nums">{formatPeso(c.monto)}</span>
                    </div>
                  ))}
                </>
              )}
            </div>
          </td>
        </tr>
      )}
    </>
  )
}

import { Externa, Grupo, externasUrl, gruposUrl } from '@/lib/deudas'
import { GruposCobranza } from '@/components/interno/GruposCobranza'
import { DeudaDetalle } from '@/components/interno/DeudaDetalle'

function ClienteCard({ cliente, ventas, externas, vendedorNombre, saldoAFavor, pendienteRecepcion }: { externas: Externa[]; cliente: Cliente; ventas: Venta[]; vendedorNombre: string; saldoAFavor: number; pendienteRecepcion: number }) {
  const { canManageData } = useAuth()
  const saldo = externas.reduce((s,d)=>s+d.saldo,0) + ventas.reduce((s, v) => s + saldoVenta(v), 0) - saldoAFavor

  return (
    <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm overflow-hidden">
      <div className="p-3 text-sm">Saldo a favor disponible: {formatPeso(saldoAFavor)}{pendienteRecepcion > 0 && <p className="text-amber-800">Hay pagos recibidos pendientes de confirmación: {formatPeso(pendienteRecepcion)}. <Link className="underline" href="/interno/recepcion-pagos">Ver recepciones permitidas</Link></p>}</div>
      {/* Cliente header */}
      <div className="bg-[oklch(0.18_0.06_240)] text-white px-6 py-4 flex items-center justify-between gap-4">
        <div>
          <h2 className="font-bold text-lg">{cliente.nombre}</h2>{canManageData && <Link className="text-sm underline" href={'/interno/trazabilidad?clienteId=' + cliente.id}>Ver trazabilidad</Link>}
          <p className="text-xs text-[oklch(0.75_0.08_240)]">Vendedor: {vendedorNombre}</p>
        </div>
        <div className="flex items-center gap-4">
          <div className="text-right">
            <p className="text-xs text-[oklch(0.75_0.08_240)]">Saldo pendiente</p>
            <p className="font-bold text-xl tabular-nums">
              {formatPeso(saldo)}
            </p>
          </div>
          <PdfButton onClick={() => downloadEstadoCuenta(cliente, ventas, saldoAFavor, pendienteRecepcion, externas)}
            disabled={saldo === 0}
            title={saldo > 0 ? 'Descargar estado de cuenta' : 'Sin saldo pendiente'}
          >

            Estado de cuenta PDF
          </PdfButton>
        </div>
      </div>

      {externas.map(d=><DeudaDetalle key={d.id} deuda={d} gestion={canManageData}/>)}
      {ventas.length === 0 ? externas.length ? null : (
        <div className="py-10 text-center text-sm text-[oklch(0.55_0.04_240)]">
          Sin saldo pendiente
        </div>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="bg-[oklch(0.97_0.01_240)] border-b border-[oklch(0.9_0.01_240)]">
                <th className="text-left py-2.5 px-4 font-semibold text-[oklch(0.4_0.06_240)]">Fecha</th>
                <th className="text-left py-2.5 px-4 font-semibold text-[oklch(0.4_0.06_240)]">Remito</th>
                <th className="text-left py-2.5 px-4 font-semibold text-[oklch(0.4_0.06_240)]">Factura</th>
                <th className="text-left py-2.5 px-4 font-semibold text-[oklch(0.4_0.06_240)]">Saldo</th>
                <th className="text-left py-2.5 px-4 font-semibold text-[oklch(0.4_0.06_240)]">Estado</th>
                <th className="text-left py-2.5 px-4 font-semibold text-[oklch(0.4_0.06_240)]">Observaciones</th>
              </tr>
            </thead>
            <tbody>
              {ventas.map(v => (
                <VentaRow key={v.id} venta={v} />
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}

export default function CuentaCorrientePage() {
  const { data } = useData()
  const { usuario, isVendedor, canManageData } = useAuth()
  const externas = useApiQuery<Externa[]>(externasUrl)
  const grupos = useApiQuery<Grupo[]>(canManageData?gruposUrl:null)
  const [grupo,setGrupo] = useState('')
  const miembros = grupos.data?.find(g=>g.id===grupo)?.clientes
  const porCliente = (id:string) => externas.data?.filter(d=>d.clienteId===id)??[]
  const query = useApiQuery<Venta[]>(isVendedor ? '/api/ventas?cuentaCorriente=true' : null)
  const resumen = useApiQuery<{clienteId:string;saldoAFavor:number;pendienteRecepcion:number}[]>('/api/saldos-cliente/resumen')
  const extra = (id:string) => resumen.data?.find(r=>r.clienteId===id)
  const vendedorId = data.vendedores.find(v => v.usuarioId === usuario?.id)?.id
  const clientesVisibles = isVendedor
    ? data.clientes.filter(c => !!vendedorId && c.vendedorId === vendedorId)
    : data.clientes
  const clientesIds = new Set(clientesVisibles.map(c => c.id))
  const ventasVisibles = isVendedor
    ? (query.data || []).filter(v => clientesIds.has(v.clienteId))
    : data.ventas
  const [search, setSearch] = useState('')
  const [vendedorFilter, setVendedorFilter] = useState('')
  const [mostrarTodos, setMostrarTodos] = useState(false)

  function getVendedorNombre(vendedorId?: string) {
    return data.vendedores.find(v => v.id === vendedorId)?.nombre ?? '—'
  }

  const saldoLocal = (id:string) => saldoCliente(ventasVisibles,id) + porCliente(id).reduce((s,d)=>s+d.saldo,0) - (extra(id)?.saldoAFavor||0)
  const totalGeneral = (externas.data??[]).filter(d=>clientesIds.has(d.clienteId)).reduce((s,d)=>s+d.saldo,0)
    - (grupos.data??[]).reduce((s,g)=>s+g.saldoAFavor,0) + ventasVisibles.reduce((s, v) => s + saldoVenta(v), 0) - (resumen.data || []).filter(r=>clientesIds.has(r.clienteId)).reduce((s,r)=>s+r.saldoAFavor,0)

  const clientesConSaldo = clientesVisibles
    .filter(c => (!miembros || miembros.includes(c.id)) && (c.activo || !!saldoLocal(c.id)))
    .filter(c => !vendedorFilter || c.vendedorId === vendedorFilter)
    .filter(c => !search || c.nombre.toLowerCase().includes(search.toLowerCase()))
    .map(cliente => ({
      cliente,
      ventas: ventasConSaldo(ventasVisibles, cliente.id),
      saldo: saldoLocal(cliente.id),
      pendiente: extra(cliente.id)?.pendienteRecepcion || 0,
    }))
    .filter(({ saldo, pendiente }) => mostrarTodos || Math.abs(saldo) > 0.005 || pendiente > 0)
    .sort((a, b) => b.saldo - a.saldo)

  if (externas.loading || externas.error || grupos.loading || grupos.error) return <QueryState loading={externas.loading||grupos.loading} error={externas.error||grupos.error} retry={()=>{externas.retry();grupos.retry()}}/>
  if (resumen.loading || resumen.error) return <QueryState loading={resumen.loading} error={resumen.error} retry={resumen.retry} />
  if (isVendedor && (query.loading || query.error)) return <QueryState loading={query.loading} error={query.error} retry={query.retry} />

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between flex-wrap gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[oklch(0.2_0.06_240)]">Cuenta Corriente</h1>
          <p className="text-sm text-[oklch(0.5_0.04_240)]">Vista consolidada por cliente</p>
        </div>
        <div className="flex items-center gap-4">
          <div className="bg-red-50 border border-red-200 rounded-xl px-5 py-3 text-center">
            <p className="text-xs text-red-600 font-medium">SALDO NETO (negativo: a favor)</p>
            <p className="text-xl font-bold text-red-700 tabular-nums">{formatPeso(totalGeneral)}</p>
          </div>
        </div>
      </div>

      {canManageData && <GruposCobranza grupos={grupos.data??[]} clientes={clientesVisibles} saldo={saldoLocal} actualizar={grupos.retry} seleccion={grupo} seleccionar={setGrupo}/>}
      <div className="flex items-center gap-3 flex-wrap">
        <input
          type="text"
          value={search}
          onChange={e => setSearch(e.target.value)}
          placeholder="Buscar cliente..."
          className="border border-[oklch(0.88_0.02_240)] rounded-lg px-3 py-2.5 text-sm focus:outline-none focus:ring-2 focus:ring-[oklch(0.42_0.14_240)] min-w-[220px]"
        />
        {!isVendedor && <select
          value={vendedorFilter}
          onChange={e => setVendedorFilter(e.target.value)}
          className="border border-[oklch(0.88_0.02_240)] rounded-lg px-3 py-2.5 text-sm focus:outline-none focus:ring-2 focus:ring-[oklch(0.42_0.14_240)]"
        >
          <option value="">Todos los vendedores</option>
          {data.vendedores.map(v => (
            <option key={v.id} value={v.id}>{v.nombre}</option>
          ))}
        </select>}
        <label className="flex items-center gap-2 text-sm text-[oklch(0.4_0.04_240)] cursor-pointer select-none">
          <input
            type="checkbox"
            checked={mostrarTodos}
            onChange={e => setMostrarTodos(e.target.checked)}
            className="rounded border-[oklch(0.8_0.02_240)]"
          />
          Ver todos los clientes (incluye al día)
        </label>
      </div>

      {clientesConSaldo.length === 0 ? (
        <div className="py-16 text-center text-sm text-[oklch(0.55_0.04_240)]">
          No hay clientes con saldo pendiente.
        </div>
      ) : (
        clientesConSaldo.map(({ cliente, ventas }) => (
          <ClienteCard
            key={cliente.id}
            cliente={cliente}
            externas={porCliente(cliente.id)}
            ventas={ventas}
            saldoAFavor={extra(cliente.id)?.saldoAFavor || 0} pendienteRecepcion={extra(cliente.id)?.pendienteRecepcion || 0}
            vendedorNombre={getVendedorNombre(cliente.vendedorId)}
          />
        ))
      )}
    </div>
  )
}
