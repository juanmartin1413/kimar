'use client'
import Link from 'next/link'
import { useApiQuery, QueryState } from './QueryState'
import { dinero } from '@/lib/cobranzas'
import { formatFecha } from '@/lib/format'
export function SaldosCliente() {
  const query = useApiQuery<{id:string;clienteNombre:string;disponible:number;fecha:string;formaPago:string}[]>('/api/saldos-cliente')
  return <section className="space-y-3 rounded-xl border bg-green-50 p-4">
    <div className="flex justify-between gap-3"><h2 className="font-bold">Pagos a distribuir</h2><button onClick={query.retry} className="underline">Actualizar</button></div>
    <p className="text-sm">Ingresos ya confirmados en Kimar, con importe disponible para aplicar a la cuenta del cliente.</p>
    <QueryState loading={query.loading} error={query.error} retry={query.retry}/>
    {query.data?.map(p=><div key={p.id} className="flex flex-wrap items-center justify-between gap-3 border-t py-3"><span>{p.clienteNombre} · {formatFecha(p.fecha)} · {p.formaPago} · <strong>{dinero(p.disponible)}</strong></span><Link className="rounded-lg border bg-white px-3 py-2 text-blue-800" href={'/interno/cobranzas/nueva?pagoId='+p.id}>Distribuir pago</Link></div>)}
    {query.data?.length===0&&<p>No hay pagos pendientes de distribución.</p>}
  </section>
}
