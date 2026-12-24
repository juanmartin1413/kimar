import type { Externa, Historico } from './deudas'
import { Venta } from './types'

// Saldo real de una venta: el total menos lo que ya se cobró (una venta "cobrado_parcial"
// no debe contar como deuda su monto completo).
export function saldoVenta(venta: Venta): number {
  if (venta.anuladaEn) return 0
  const cobrado = venta.cobranzas
    .filter(c => c.estado === 'cobrado')
    .reduce((s, c) => s + c.monto, 0)
  return venta.total - (venta.creditoAplicado ?? 0) - cobrado
}

// Fecha de la cuota pendiente más próxima de la venta, si tiene alguna planificada.
export function proximoVencimiento(venta: Venta): string | undefined {
  if (venta.anuladaEn) return undefined
  const pendientes = venta.cobranzas
    .filter(c => c.estado === 'pendiente')
    .map(c => c.fecha)
    .sort()
  return pendientes[0]
}

export function ventasConSaldo(ventas: Venta[], clienteId: string): Venta[] {
  return ventas.filter(v => v.clienteId === clienteId && Math.abs(saldoVenta(v)) > 0.005)
}

export function saldoCliente(ventas: Venta[], clienteId: string): number {
  return ventasConSaldo(ventas, clienteId).reduce((s, v) => s + saldoVenta(v), 0)
}

export type MovimientoCuenta = {
  id: string
  origen: 'manual' | 'libre' | 'venta'
  fecha: string
  vence?: string
  remito?: string
  factura?: string
  total: number
  saldo: number
  credito: number
  anulada: boolean
  pagos: (Historico & { historico?: boolean })[]
  venta?: Venta
  externa?: Externa
}

export function estadoMovimiento(m: MovimientoCuenta) {
  if (m.anulada) return 'Anulada'
  if (m.saldo <= 0.005) return 'Pagada'
  return m.total - m.saldo > 0.005 ? 'Parcial' : 'Pendiente'
}

export function movimientosCuenta(ventas: Venta[], externas: Externa[]): MovimientoCuenta[] {
  const lista: MovimientoCuenta[] = ventas.map(v => ({
    id: v.id, origen: 'venta', fecha: v.fechaEntrega,
    vence: proximoVencimiento(v) ?? v.vencimiento,
    remito: v.nroRemito, factura: v.nroFactura, total: v.total, saldo: saldoVenta(v),
    credito: v.anuladaEn ? 0 : v.creditoAplicado ?? 0, anulada: !!v.anuladaEn, venta: v,
    pagos: v.cobranzas.filter(c => c.estado === 'cobrado').map(c => ({
      fecha: c.fechaCobro || c.fecha, formaPago: c.formaPago, monto: c.monto,
    })),
  }))
  for (const d of externas) {
    const x = d.datos
    lista.push({
      id: d.id, origen: d.origen === 'libre' ? 'libre' : 'manual',
      fecha: x.fechaOperacion, vence: x.vencimiento, remito: x.remito,
      factura: d.nroFactura || x.factura, total: x.total, saldo: d.saldo,
      credito: 0, anulada: d.estado === 'cancelado', externa: d,
      pagos: [...(x.historicos ?? []).map(p => ({ ...p, historico: true })), ...(d.pagos ?? [])],
    })
  }
  for (const m of lista) m.pagos.sort((a, b) => a.fecha.localeCompare(b.fecha))
  return lista.sort((a, b) => b.fecha.localeCompare(a.fecha) || (a.id ?? '').localeCompare(b.id ?? ''))
}

export const origenCuenta = { manual: 'Manual', libre: 'Factura libre', venta: 'Venta por sistema' }
