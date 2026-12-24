'use client'

import Link from 'next/link'
import { AccionesEstadoCuenta } from '@/components/interno/AccionesEstadoCuenta'

import { useState } from 'react'
import { useAuth } from '@/contexts/AuthContext'
import { QueryState, useApiQuery } from '@/components/interno/QueryState'
import { useData } from '@/contexts/DataContext'
import { Cliente, Venta } from '@/lib/types'
import { formatPesoFiscal as formatPeso, formatFecha } from '@/lib/format'
import { api } from '@/lib/api'
import { downloadRemito } from '@/lib/remitoPdf'
import { PdfButton } from '@/components/interno/PdfButton'
import { Externa, Grupo, externasUrl, gruposUrl } from '@/lib/deudas'
import { GruposCobranza } from '@/components/interno/GruposCobranza'
import { saldoVenta, saldoCliente, MovimientoCuenta, estadoMovimiento, movimientosCuenta, origenCuenta } from '@/lib/cuentaCorriente'

const colorOrigen = {
  manual: 'bg-orange-100 text-orange-900',
  libre: 'bg-purple-100 text-purple-900',
  venta: 'bg-blue-100 text-blue-900',
}

function Movimiento({ m, gestion }: { m: MovimientoCuenta; gestion: boolean }) {
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState('')
  const { venta, externa } = m
  const estado = estadoMovimiento(m)
  const datos = externa?.datos
  async function descargar(accion: () => Promise<void>) {
    setOcupado(true)
    setError('')
    try { await accion() }
    catch (e) { setError(e instanceof Error ? e.message : 'No se pudo descargar el documento.') }
    finally { setOcupado(false) }
  }
  return <div className="flex flex-wrap items-start gap-3 border-b p-4 text-sm">
    <details className="min-w-0 flex-auto basis-96">
      <summary className="cursor-pointer leading-7">
        <span className={'rounded-full px-2 py-1 text-xs font-semibold ' + colorOrigen[m.origen]}>{origenCuenta[m.origen]}</span>
        {' '}{formatFecha(m.fecha)}
        {m.remito && ' · Rem. ' + m.remito}{m.factura && ' · FC ' + m.factura}
        {' · Vence '}{m.vence ? formatFecha(m.vence) : '—'}
        {' · '}<strong className={m.saldo > 0 ? 'text-red-800' : 'text-slate-600'}>{estado} · {formatPeso(m.saldo)}</strong>
      </summary>
      <div className="mt-3 space-y-2 break-words">
        {venta?.items.map(item => <p key={item.id}>{item.descripcion} · {item.cantidad} × {formatPeso(item.precioUnitario)} = {formatPeso(item.subtotal)}</p>)}
        {datos?.items.map((item,k) => <p key={k}>{item.descripcion} · {item.cantidad} {item.unidad} × {formatPeso(item.precio)}</p>)}
        <p>Total original {formatPeso(m.total)} {datos?.emisor}</p>
        {datos?.factura && datos.factura !== m.factura && <p>FC externa {datos.factura}</p>}
        <p>{venta?.observaciones || datos?.observaciones} {datos?.motivo}</p>
        {m.credito > 0 && <p>Crédito aplicado · {formatPeso(m.credito)}</p>}
        {m.pagos.map((p,k) => <p key={k}>{p.historico ? 'Pago histórico' : 'Pago'} · {formatFecha(p.fecha)} · {p.formaPago} · {formatPeso(p.monto)}</p>)}
        {venta?.cobranzas.filter(c => c.estado === 'pendiente').map(c => <p key={c.id}>Compromiso · {formatFecha(c.fecha)} · {formatPeso(c.monto)}</p>)}
        {gestion && externa?.editable && !m.anulada && <Link className="text-blue-800 underline" href={'/interno/cobranzas/deuda?id='+m.id}>Corregir deuda</Link>}
        {gestion && externa && m.saldo > 0 && <Link className="ml-4 text-blue-800 underline" href={'/interno/cobranzas/nueva?compromisoId='+m.id}>Cobrar</Link>}
      </div>
    </details>
    {venta && m.remito?.trim() && <PdfButton disabled={ocupado} onClick={() => descargar(() => downloadRemito(venta))}>Remito PDF</PdfButton>}
    {(venta?.facturaDisponible || externa?.facturaDisponible) && <PdfButton disabled={ocupado} onClick={() => descargar(() =>
      api.download((venta ? '/api/ventas' : externasUrl) + '/' + m.id + '/factura/pdf', 'FC-A-' + m.factura + '.pdf')
    )}>Factura PDF</PdfButton>}
    {error && <p role="alert" className="w-full text-red-800">{error}</p>}
  </div>
}

function ClienteCard({ cliente, ventas, externas, vendedorNombre, saldoAFavor, pendienteRecepcion }: { externas: Externa[]; cliente: Cliente; ventas: Venta[]; vendedorNombre: string; saldoAFavor: number; pendienteRecepcion: number }) {
  const { canManageData } = useAuth()
  const saldo = externas.reduce((s,d)=>s+d.saldo,0) + ventas.reduce((s, v) => s + saldoVenta(v), 0) - saldoAFavor

  return (
    <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm overflow-hidden">
      <div className="p-3 text-sm">Saldo a favor disponible: {formatPeso(saldoAFavor)}{pendienteRecepcion > 0 && <p className="text-amber-800">Hay pagos recibidos pendientes de confirmación: {formatPeso(pendienteRecepcion)}. <Link className="underline" href="/interno/recepcion-pagos">Ver recepciones permitidas</Link></p>}</div>
      {/* Cliente header */}
      <div className="bg-[oklch(0.18_0.06_240)] text-white px-6 py-4 flex flex-wrap items-center justify-between gap-4">
        <div>
          <h2 className="font-bold text-lg">{cliente.nombre}</h2>{canManageData && <Link className="text-sm underline" href={'/interno/trazabilidad?clienteId=' + cliente.id}>Ver trazabilidad</Link>}
          <p className="text-xs text-[oklch(0.75_0.08_240)]">Vendedor: {vendedorNombre}</p>
        </div>
        <div className="flex flex-wrap items-center gap-4">
          <div className="text-right">
            <p className="text-xs text-[oklch(0.75_0.08_240)]">Saldo pendiente</p>
            <p className="font-bold text-xl tabular-nums">
              {formatPeso(saldo)}
            </p>
          </div>
          <AccionesEstadoCuenta estado={{ cliente, ventas, saldoAFavor, pendienteRecepcion, externas }} />
        </div>
      </div>

      {movimientosCuenta(ventas, externas).map(m => <Movimiento key={m.origen + m.id} m={m} gestion={canManageData} />)}
      {!ventas.length && !externas.length && <p className="p-6 text-center text-sm">Sin movimientos</p>}
    </div>
  )
}

function agruparPorCliente<T extends { clienteId: string }>(lista: T[]) {
  const grupos = new Map<string, T[]>()
  for (const item of lista) {
    const grupo = grupos.get(item.clienteId)
    if (grupo) grupo.push(item)
    else grupos.set(item.clienteId, [item])
  }
  return grupos
}

export default function CuentaCorrientePage() {
  const { data } = useData()
  const { usuario, isVendedor, canManageData } = useAuth()
  const externas = useApiQuery<Externa[]>(externasUrl)
  const grupos = useApiQuery<Grupo[]>(canManageData?gruposUrl:null)
  const [grupo,setGrupo] = useState('')
  const miembros = grupos.data?.find(g=>g.id===grupo)?.clientes
  const externasPorCliente = agruparPorCliente(externas.data ?? [])
  const porCliente = (id: string) => externasPorCliente.get(id) ?? []
  const query = useApiQuery<Venta[]>('/api/ventas?cuentaCorriente=true&comercial=todas')
  const resumen = useApiQuery<{clienteId:string;saldoAFavor:number;pendienteRecepcion:number}[]>('/api/saldos-cliente/resumen')
  const extra = (id:string) => resumen.data?.find(r=>r.clienteId===id)
  const vendedorId = data.vendedores.find(v => v.usuarioId === usuario?.id)?.id
  const clientesVisibles = isVendedor
    ? data.clientes.filter(c => !!vendedorId && c.vendedorId === vendedorId)
    : data.clientes
  const clientesIds = new Set(clientesVisibles.map(c => c.id))
  const ventasVisibles = (query.data || []).filter(v => clientesIds.has(v.clienteId))
  const ventasPorCliente = agruparPorCliente(ventasVisibles)
  const [search, setSearch] = useState('')
  const [vendedorFilter, setVendedorFilter] = useState('')
  const [mostrarTodos, setMostrarTodos] = useState(false)

  function getVendedorNombre(vendedorId?: string) {
    return data.vendedores.find(v => v.id === vendedorId)?.nombre ?? '—'
  }

  const saldoLocal = (id:string) => saldoCliente(ventasPorCliente.get(id) ?? [],id) + porCliente(id).reduce((s,d)=>s+d.saldo,0) - (extra(id)?.saldoAFavor||0)
  const totalGeneral = (externas.data??[]).filter(d=>clientesIds.has(d.clienteId)).reduce((s,d)=>s+d.saldo,0)
    - (grupos.data??[]).reduce((s,g)=>s+g.saldoAFavor,0) + ventasVisibles.reduce((s, v) => s + saldoVenta(v), 0) - (resumen.data || []).filter(r=>clientesIds.has(r.clienteId)).reduce((s,r)=>s+r.saldoAFavor,0)

  const clientesConSaldo = clientesVisibles
    .filter(c => (!miembros || miembros.includes(c.id)) && (c.activo || !!saldoLocal(c.id)))
    .filter(c => !vendedorFilter || c.vendedorId === vendedorFilter)
    .filter(c => !search || c.nombre.toLowerCase().includes(search.toLowerCase()))
    .map(cliente => ({
      cliente,
      ventas: ventasPorCliente.get(cliente.id) ?? [],
      saldo: saldoLocal(cliente.id),
      pendiente: extra(cliente.id)?.pendienteRecepcion || 0,
    }))
    .filter(({ saldo, pendiente }) => mostrarTodos || Math.abs(saldo) > 0.005 || pendiente > 0)
    .sort((a, b) => b.saldo - a.saldo)

  if (externas.loading || externas.error || grupos.loading || grupos.error) return <QueryState loading={externas.loading||grupos.loading} error={externas.error||grupos.error} retry={()=>{externas.retry();grupos.retry()}}/>
  if (resumen.loading || resumen.error) return <QueryState loading={resumen.loading} error={resumen.error} retry={resumen.retry} />
  if (query.loading || query.error) return <QueryState loading={query.loading} error={query.error} retry={query.retry} />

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
