'use client'
import { CorreccionPago, ArchivosRecepcion } from './CorreccionPago'
import { useParams } from 'next/navigation'
import { useAuth } from '@/contexts/AuthContext'
import { PagoCliente, dinero } from '@/lib/cobranzas'
import { formatFecha } from '@/lib/format'
import { WorkPage } from './WorkPage'
import { QueryState, useApiQuery } from './QueryState'
import { AdjuntosPago } from './AdjuntosPago'
import { DocumentosVenta } from './DocumentosVenta'
export default function PagoDetailPage() {
  const { id } = useParams<{ id: string }>(); const { canManageData } = useAuth()
  const query = useApiQuery<PagoCliente[]>(canManageData ? '/api/cobranzas/pagos' : null)
  const detalle = query.data?.find(p => p.id === id)
  return <WorkPage title="Detalle del pago" fallback="/interno/cobranzas"><QueryState loading={query.loading} error={query.error} retry={query.retry}>
  {query.data && !detalle && <p role="alert">No se encontró el pago.</p>}
      {detalle && <><p>{detalle.clienteNombre} · {formatFecha(detalle.fecha)} · {detalle.formaPago}</p><p className="font-bold">{dinero(detalle.monto)}</p>{detalle.observaciones && <p>{detalle.observaciones}</p>}
        <div className="overflow-x-auto rounded-lg border"><table className="w-full text-sm">
          <thead className="bg-slate-50 text-left"><tr><th className="p-3">Documentos de la venta</th><th className="p-3 text-right">Monto aplicado</th></tr></thead>
          <tbody>{detalle.imputaciones.map(i => <tr key={i.cobranzaId} className="border-t">
            <td className="p-3">{i.clienteNombre} <DocumentosVenta nroRemito={i.nroRemito} nroFactura={i.nroFactura} /></td>
            <td className="p-3 text-right font-medium whitespace-nowrap">{dinero(i.monto)}</td>
          </tr>)}</tbody>
        </table></div><CorreccionPago key={detalle.id} pago={detalle} actualizar={query.retry} />
        {detalle.recepcionId && <ArchivosRecepcion id={detalle.recepcionId}/>}
        <AdjuntosPago soloLectura={!!detalle.anuladoEn} key={detalle.id} pagoId={detalle.id} /></>}

  </QueryState></WorkPage>
}
