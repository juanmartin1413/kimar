import { Externa } from '@/lib/deudas'
import { formatPesoFiscal as formatPeso, formatFecha } from '@/lib/format'
import Link from 'next/link'

export function Origen({ origen }: { origen?: string }) {
  const [nombre, estilo] = origen === 'manual' ? ['Manual','bg-orange-100 text-orange-900'] :
    origen === 'libre' ? ['Factura libre','bg-purple-100 text-purple-900'] : ['Venta','bg-blue-100 text-blue-900']
  return <span className={'inline-block rounded-full px-2 py-1 text-xs font-semibold ' + estilo}>{nombre}</span>
}

export function DeudaDetalle({ deuda: d, gestion }: { deuda: Externa; gestion: boolean }) {
  const x = d.datos
  return <details className="border-b p-4 text-sm">
    <summary className="cursor-pointer"><Origen origen={d.origen}/> {formatFecha(x.fechaOperacion)} · {d.clienteNombre} · {x.remito && 'Rem. ' + x.remito} {d.nroFactura && 'FC ' + d.nroFactura} · Vence {formatFecha(x.vencimiento)} · <strong>{d.estado === 'cancelado' ? 'Anulada' : d.saldo ? formatPeso(d.saldo) : 'Pagada'}</strong></summary>
    <div className="mt-3 space-y-2">
      {x.items.map((i,k) => <p key={k}>{i.descripcion} · {i.cantidad} {i.unidad} × {formatPeso(i.precio)}</p>)}
      <p>Total original {formatPeso(x.total)} {x.emisor} {x.factura && ' · FC externa ' + x.factura}</p>
      <p>{x.observaciones} {x.motivo}</p>
      {x.historicos.map((p,k) => <p key={k}>Pago histórico · {formatFecha(p.fecha)} · {p.formaPago} · {formatPeso(p.monto)}</p>)}
      {d.pagos.map((p,k) => <p key={k}>Cobro · {formatFecha(p.fecha)} · {p.formaPago} · {formatPeso(p.monto)}</p>)}
      {gestion && d.editable && <Link className="text-blue-800 underline" href={'/interno/cobranzas/deuda?id='+d.id}>Corregir deuda</Link>}
      {gestion && d.saldo > 0 && <Link className="ml-4 text-blue-800 underline" href={'/interno/cobranzas/nueva?compromisoId='+d.id}>Cobrar</Link>}
    </div>
  </details>
}
