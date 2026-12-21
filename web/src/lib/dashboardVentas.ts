import type { Producto, Venta } from './types'

const fechaArgentina = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Argentina/Buenos_Aires', year: 'numeric', month: '2-digit', day: '2-digit',
})

export type PeriodoVentas = 'diario' | 'semanal' | 'mensual'
export type RangoVentas = { desde: string; hasta: string }

const diaMs = 86400000
const iso = (ms: number) => new Date(ms).toISOString().slice(0, 10)
const mesDe = (fecha: string) => Number(fecha.slice(0, 4)) * 12 + Number(fecha.slice(5, 7)) - 1

export function rangoPredeterminado(periodo: PeriodoVentas, hoy: string): RangoVentas {
  const desde = periodo === 'mensual'
    ? iso(Date.UTC(Number(hoy.slice(0, 4)), Number(hoy.slice(5, 7)) - 12, 1))
    : iso(Date.parse(hoy) - (periodo === 'diario' ? 29 : 83) * diaMs)
  return { desde, hasta: hoy }
}

export function resumenVentas(ventas: Venta[], productos: Producto[], periodo: PeriodoVentas, hoy: string,
  { desde, hasta } = rangoPredeterminado(periodo, hoy), diaSeleccionado?: string) {
  const inicio = Date.parse(desde)
  const fin = Date.parse(hasta)
  const dias = (fin - inicio) / diaMs + 1
  const cantidad = periodo === 'mensual' ? mesDe(hasta) - mesDe(desde) + 1
    : periodo === 'semanal' ? Math.ceil(dias / 7) : dias
  // Las semanas se cuentan hacia atrás desde el último día del rango.
  const chartData = Array.from({ length: cantidad }, (_, i) => {
    const fecha = i === 0 ? desde : periodo === 'mensual'
      ? iso(Date.UTC(Number(desde.slice(0, 4)), Number(desde.slice(5, 7)) - 1 + i, 1))
      : iso(inicio + (periodo === 'semanal' ? dias - (cantidad - i) * 7 : i) * diaMs)
    const m = Number(fecha.slice(5, 7))
    const label = periodo === 'mensual' ? `${m}/${fecha.slice(2, 4)}`
      : periodo === 'semanal' ? `S${i + 1}` : `${Number(fecha.slice(8))}/${m}`
    return { inicio: fecha, label, total: 0 }
  })
  const seleccionado = periodo === 'diario' ? chartData.find(d => d.inicio === diaSeleccionado) : undefined
  const catalogo = new Map(productos.map(p => [p.id, p]))
  const kilos = new Map<string, number>()
  let cantVentas = 0
  for (const venta of ventas) {
    if (venta.anuladaEn || venta.estadoComercial === 'anulada') continue
    const fecha = venta.fechaCreacion.length === 10 ? venta.fechaCreacion : fechaArgentina.format(new Date(venta.fechaCreacion))
    if (fecha > hasta || fecha < desde) continue
    const indice = periodo === 'mensual' ? mesDe(fecha) - mesDe(desde)
      : periodo === 'semanal' ? cantidad - 1 - Math.floor((fin - Date.parse(fecha)) / (7 * diaMs))
      : (Date.parse(fecha) - inicio) / diaMs
    const barra = chartData[indice]
    barra.total += venta.total - (venta.creditoAplicado ?? 0)
    if (seleccionado && barra !== seleccionado) continue
    cantVentas++
    for (const item of venta.items) {
      if (catalogo.get(item.productoId)?.unidad !== 'kg') continue
      kilos.set(item.productoId, (kilos.get(item.productoId) ?? 0) + item.cantidad)
    }
  }
  const porProducto = Array.from(kilos, ([id, kg]) => ({ id, nombre: catalogo.get(id)!.nombre, kg }))
    .sort((a, b) => b.kg - a.kg)
  const totalPeriodo = chartData.reduce((s, d) => s + d.total, 0)
  const totalDetalle = seleccionado?.total ?? totalPeriodo
  return { chartData, porProducto, totalPeriodo, totalDetalle, cantVentas, ticketPromedio: cantVentas ? totalDetalle / cantVentas : 0 }
}
