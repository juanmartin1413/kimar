'use client'

import { useApiQuery } from './QueryState'
import { useData } from '@/contexts/DataContext'
import { formatPesoFiscal as formatPeso } from '@/lib/format'
import { downloadEstadoCuenta } from '@/lib/estadoCuentaPdf'
import { ventasConSaldo } from '@/lib/cuentaCorriente'
import { Externa, externasUrl } from '@/lib/deudas'
import { Venta } from '@/lib/types'

interface Cuenta {
  saldo: number
  operaciones: { ventaId: string; nroRemito?: string; vencimiento: string; total: number; credito: number; cobrado: number; saldo: number;
    pagos: { id: string; fecha: string; monto: number; formaPago: string }[] }[]
}

export function EstadoCuentaCliente({ clienteId }: { clienteId: string }) {
  const { data } = useData()
  const cliente = data.clientes.find(c => c.id === clienteId)
  const query = useApiQuery<Cuenta>(clienteId ? '/api/cobranzas/cuenta/' + clienteId : null)
  const externas = useApiQuery<Externa[]>(clienteId?externasUrl+'?clienteId='+clienteId:null)
  const ventasQuery = useApiQuery<Venta[]>(clienteId ? `/api/ventas?cuentaCorriente=true&clienteId=${encodeURIComponent(clienteId)}` : null)
  const resumen = useApiQuery<{clienteId:string;saldoAFavor:number;pendienteRecepcion:number}[]>('/api/saldos-cliente/resumen')
  const extra = resumen.data?.find(r => r.clienteId === clienteId)
  const cuenta = query.data
  const error = query.error
  if (!clienteId) return null
  return <div className="rounded-lg border border-amber-200 bg-amber-50 p-3 text-sm text-amber-950">
    {error ? <p role="alert">{error} <button type="button" className="underline" onClick={() => query.retry()}>Reintentar</button></p> : <div className="flex justify-between gap-3">
      <p>Estado de cuenta: <strong>{resumen.error ? 'No se pudo consultar el saldo a favor' : cuenta && !resumen.loading ? formatPeso(cuenta.saldo - (extra?.saldoAFavor || 0)) : 'Consultando…'}</strong></p>
      <button type="button" disabled={!externas.data || !!externas.error || resumen.loading || !!resumen.error || !cuenta || !cliente || ventasQuery.loading || !!ventasQuery.error || !ventasQuery.data} className="underline disabled:opacity-50" onClick={() => {
        if (cliente && ventasQuery.data) downloadEstadoCuenta(cliente, ventasConSaldo(ventasQuery.data, clienteId), extra?.saldoAFavor || 0, extra?.pendienteRecepcion || 0, externas.data)
      }}>Descargar detalle</button>
    </div>}
    {extra && <p>Saldo a favor disponible: {formatPeso(extra.saldoAFavor)}. {extra.pendienteRecepcion > 0 && <>Hay pagos recibidos pendientes de confirmación: {formatPeso(extra.pendienteRecepcion)}.</>}</p>}
    {externas.error && <button type="button" onClick={externas.retry}>Reintentar consulta de deudas</button>}
    {ventasQuery.error && <p role="alert" className="mt-2">No se pudo cargar el detalle. <button type="button" className="underline" onClick={ventasQuery.retry}>Reintentar descarga</button></p>}
  </div>
}
