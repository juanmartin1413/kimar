'use client'

import { SaldosCliente } from '@/components/interno/SaldosCliente'
import { useRouter } from 'next/navigation'
import { workHref } from '@/lib/workNavigation'
import { useListState, useListScroll } from '@/components/interno/useListState'
import { useData } from '@/contexts/DataContext'
import { useAuth } from '@/contexts/AuthContext'
import { QueryState, useApiQuery } from '@/components/interno/QueryState'
import { PagoCliente, dinero } from '@/lib/cobranzas'
import { formatFecha, today } from '@/lib/format'
import { DocumentosVenta } from '@/components/interno/DocumentosVenta'

import { Grupo, gruposUrl } from '@/lib/deudas'
import { Externa, externasUrl } from '@/lib/deudas'
import { DeudaDetalle, Origen } from '@/components/interno/DeudaDetalle'

export default function CobranzasPage() {
  const router = useRouter(); useListScroll()
  const { data } = useData()
  const { canManageData } = useAuth()
  const [tab, setTab] = useListState('tab', 'agenda')
  const [filter, setFilter] = useListState('vencimiento', 'todos')
  const [forma, setForma] = useListState('medio')
  const [cliente, setCliente] = useListState('cliente')
  const [grupo,setGrupo] = useListState('grupo')
  const [origen,setOrigen] = useListState('origen')
  const grupos = useApiQuery<Grupo[]>(canManageData?gruposUrl:null)
  const miembros = grupos.data?.find(g=>g.id===grupo)?.clientes ?? []
  const externas = useApiQuery<Externa[]>(tab==='externas'?externasUrl:null)
  const coincide = (id:string, tipo?:string) => (!cliente || id===cliente) && (!grupo || miembros.includes(id)) && (!origen || tipo===origen)
  const payments = useApiQuery<PagoCliente[]>(canManageData ? '/api/cobranzas/pagos' : null)
  const pagos = payments.data || []
  const pendientes = data.cobranzas.filter(c => c.estado === 'pendiente')
  const filas = pendientes.filter(c => coincide(c.clienteId,c.origen) && (filter === 'todos' || (filter === 'vencido' ? c.fecha < today() : filter === 'hoy' ? c.fecha === today() : c.fecha > today()))).sort((a,b) => a.fecha.localeCompare(b.fecha))
  const historial = pagos.filter(p => (!grupo || p.grupoId===grupo || miembros.includes(p.clienteId)) && (!cliente || p.clienteId === cliente || p.imputaciones.some(i=>i.clienteId===cliente)) && (!forma || p.formaPago === forma))
  const button = 'rounded-lg border px-4 py-2 text-sm'
  return <div className="space-y-5">
    {canManageData && <SaldosCliente />}
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div><h1 className="text-2xl font-bold">Cobranzas</h1><p className="text-sm text-gray-600">Compromisos y pagos recibidos</p></div>
      <p className="rounded-lg bg-amber-50 border border-amber-200 p-3">Pendiente a cobrar: <strong>{dinero((tab==='agenda'?filas:pendientes).reduce((n,c) => n + c.monto, 0))}</strong></p>
      {canManageData && <button className={button} onClick={()=>router.push(workHref('/interno/cobranzas/deuda'))}>+ Nueva deuda</button>}
      {canManageData && <button className={button + ' bg-blue-800 text-white'} onClick={() => { router.push(workHref('/interno/cobranzas/nueva')) }}>Ingresar cobro</button>}
    </div>
    <div className="flex flex-wrap gap-2">
      <button className={button + (tab === 'agenda' ? ' bg-blue-100' : '')} onClick={() => setTab('agenda')}>Agenda de cobros</button>
      <button className={button + (tab === 'pagos' ? ' bg-blue-100' : '')} onClick={() => setTab('pagos')}>Pagos recibidos</button>
      <button className={button + (tab==='externas'?' bg-blue-100':'')} onClick={()=>{setTab('externas');setOrigen('')}}>Deudas externas</button>
      {canManageData && <select aria-label="Grupo" className={button} value={grupo} onChange={e=>setGrupo(e.target.value)}><option value="">Todos los grupos</option>{grupos.data?.map(g=><option key={g.id} value={g.id}>{g.nombre}</option>)}</select>}
      {tab!=='pagos' && <select aria-label="Origen" className={button} value={origen} onChange={e=>setOrigen(e.target.value)}><option value="">Todos los orígenes</option>{tab==='agenda'&&<option value="venta">Venta</option>}<option value="manual">Manual</option><option value="libre">Factura libre</option></select>}
      <select aria-label="Filtrar por cliente" className={button} value={cliente} onChange={e => setCliente(e.target.value)}><option value="">Todos los clientes</option>{data.clientes.map(c => <option value={c.id} key={c.id}>{c.nombre}</option>)}</select>
      {tab === 'agenda' ? <select aria-label="Filtrar vencimientos" className={button} value={filter} onChange={e => setFilter(e.target.value)}><option value="todos">Todos los pendientes</option><option value="vencido">Vencidos</option><option value="hoy">Hoy</option><option value="proximo">Próximos</option></select>
        : tab==='pagos' && <select aria-label="Filtrar medio de pago" className={button} value={forma} onChange={e => setForma(e.target.value)}><option value="">Todos los medios</option><option value="efectivo">Efectivo</option><option value="transferencia">Transferencia</option><option value="cheque">Cheque</option></select>}
    </div>
    {payments.error && <QueryState error={payments.data ? 'No se pudo actualizar. Se muestran los últimos pagos disponibles.' : payments.error} retry={payments.retry} />}
    {payments.loading && tab === 'pagos' && <QueryState loading />}
    {tab==='externas' ? <section className="rounded-xl border bg-white">
      <QueryState loading={externas.loading} error={externas.error} retry={externas.retry}/>
      {externas.data?.filter(x=>coincide(x.clienteId,x.origen)).map(x=><DeudaDetalle key={x.id} deuda={x} gestion={canManageData}/>)}
      {externas.data && !externas.data.some(x=>coincide(x.clienteId,x.origen)) && <p className="p-4">Sin deudas externas para esta selección.</p>}
    </section> : <div className="rounded-xl border bg-white overflow-x-auto"><table className="w-full text-sm">
      <thead><tr className="text-left bg-gray-50"><th className="p-3">{tab === 'agenda' ? 'Vencimiento' : 'Fecha de pago'}</th><th>Cliente</th><th>{tab === 'agenda' ? 'Saldo pendiente' : 'Monto recibido'}</th><th>{tab === 'agenda' ? 'Origen / estado' : 'Medio'}</th><th /></tr></thead>
      <tbody>{tab === 'agenda' ? filas.map(c => {
        const venta = data.ventas.find(v => v.id === c.ventaId)
        const parcial = venta?.estado === 'cobrado_parcial' || (c.totalOriginal??0)>c.monto
        return <tr key={c.id} className="border-t"><td className="p-3">{formatFecha(c.fecha)}{c.fechaOperacion && <p className="text-xs text-slate-600">Operación {formatFecha(c.fechaOperacion)}</p>}</td><td>{data.clientes.find(x => x.id === c.clienteId)?.nombre}</td><td className="font-semibold">{dinero(c.monto)}</td>
          <td className="py-2"><Origen origen={c.origen}/> <DocumentosVenta nroRemito={c.nroRemito??venta?.nroRemito} nroFactura={c.nroFactura??venta?.nroFactura} /><p className={c.fecha < today() ? 'text-red-700' : 'text-amber-800'}>{c.fecha < today() ? 'Vencido' : 'Pendiente'}{parcial ? ' · Pago parcial' : ''}</p></td>
          <td className="p-3">{canManageData && <button className="text-blue-800 underline" onClick={() => { router.push(workHref('/interno/cobranzas/nueva?compromisoId=' + c.id)) }}>Cobrar</button>}</td></tr>
      }) : historial.map(p => <tr key={p.id} className="border-t"><td className="p-3">{formatFecha(p.fecha)}</td><td>{p.clienteNombre}</td><td className="font-semibold">{p.anuladoEn ? <span className="text-red-700">ANULADO · <s>{dinero(p.monto)}</s></span> : dinero(p.monto)}</td><td>{p.formaPago}</td><td className="p-3"><button className="text-blue-800 underline" onClick={() => router.push(workHref('/interno/cobranzas/pagos/' + p.id))}>Detalle y comprobantes</button></td></tr>)}
      {(tab === 'agenda' ? !filas.length : !payments.loading && !payments.error && !historial.length) && <tr><td colSpan={5} className="p-10 text-center text-gray-500">Sin registros en esta categoría.</td></tr>}
      </tbody></table></div>}
  </div>
}
