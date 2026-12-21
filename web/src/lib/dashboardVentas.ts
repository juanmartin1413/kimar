import type { Producto, Venta } from './types'

const fechaArgentina = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Argentina/Buenos_Aires', year: 'numeric', month: '2-digit', day: '2-digit',
})

export function resumenVentas(ventas: Venta[], productos: Producto[], periodo: 'diario' | 'semanal' | 'mensual', hoy: string) {
  const [anio, mes, dia] = hoy.split('-').map(Number)
  const cantidad = periodo === 'diario' ? 30 : 12
  const chartData = Array.from({ length: cantidad }, (_, i) => {
    const atras = cantidad - 1 - i
    const inicio = new Date(periodo === 'mensual'
      ? Date.UTC(anio, mes - 1 - atras, 1)
      : Date.UTC(anio, mes - 1, dia - (periodo === 'semanal' ? atras * 7 + 6 : atras)))
    const m = inicio.getUTCMonth() + 1
    const label = periodo === 'mensual' ? `${m}/${String(inicio.getUTCFullYear()).slice(2)}`
      : periodo === 'semanal' ? `S${i + 1}` : `${inicio.getUTCDate()}/${m}`
    return { inicio: inicio.toISOString().slice(0, 10), label, total: 0 }
  })
  const catalogo = new Map(productos.map(p => [p.id, p]))
  const kilos = new Map<string, number>()
  let cantVentas = 0
  for (const venta of ventas) {
    if (venta.anuladaEn || venta.estadoComercial === 'anulada') continue
    const fecha = venta.fechaCreacion.length === 10 ? venta.fechaCreacion : fechaArgentina.format(new Date(venta.fechaCreacion))
    if (fecha > hoy || fecha < chartData[0].inicio) continue
    const barra = chartData.findLast(d => d.inicio <= fecha)
    if (!barra) continue
    barra.total += venta.total - (venta.creditoAplicado ?? 0)
    cantVentas++
    for (const item of venta.items) {
      if (catalogo.get(item.productoId)?.unidad !== 'kg') continue
      kilos.set(item.productoId, (kilos.get(item.productoId) ?? 0) + item.cantidad)
    }
  }
  const porProducto = Array.from(kilos, ([id, kg]) => ({ id, nombre: catalogo.get(id)!.nombre, kg }))
    .sort((a, b) => b.kg - a.kg)
  const totalPeriodo = chartData.reduce((s, d) => s + d.total, 0)
  return { chartData, porProducto, totalPeriodo, cantVentas, ticketPromedio: cantVentas ? totalPeriodo / cantVentas : 0 }
}
