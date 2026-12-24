export type Grupo = { id: string; nombre: string; clientes: string[]; saldoAFavor: number; pendienteRecepcion: number }
export type Linea = { descripcion: string; unidad: string; cantidad: number; precio: number }
export type Historico = { fecha: string; monto: number; formaPago: string }
export type Datos = {
  clienteId: string; fechaOperacion: string; vencimiento: string; total: number
  remito?: string; factura?: string; emisor?: string; observaciones?: string; motivo?: string
  items: Linea[]; historicos: Historico[]
}
export type Externa = {
  facturaDisponible?: boolean
  id: string; clienteId: string; clienteNombre: string; revisionId: string; origen: string
  estado: string; datos: Datos; pagos: Historico[]; saldo: number; editable: boolean; nroFactura?: string
}
export type Factura = { clienteId?: string; numero: string; receptorRazonSocial: string; total: number; fecha: string; items: Linea[]; deudaId?: string; anulada: boolean }
export const externasUrl = '/api/cobranzas/externas'
export const gruposUrl = '/api/cobranzas/grupos'
