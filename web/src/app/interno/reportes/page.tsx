'use client'

import { useAuth } from '@/contexts/AuthContext'
import Link from 'next/link'
import { useState } from 'react'
import { QueryState, useApiQuery } from '@/components/interno/QueryState'
import type { Linea } from '@/components/interno/AnulacionVenta'
import { formatPesoFiscal, today } from '@/lib/format'

type Fila = { id: string; nroRemito: string; anuladaEn: string; cliente: string; vendedor: string; responsable: string; motivo: string; total: number; liberado: number; fiscal: string; lineas: Linea[] }
type Reporte = { registradas: number; anuladasAlCierre: number; items: Fila[] }
const dimensiones = { vendedor: 'Vendedor', cliente: 'Cliente', responsable: 'Responsable', motivo: 'Motivo' }

export default function ReportesPage() {
  const { canSeeReportes } = useAuth()
  const [desde, setDesde] = useState(today().slice(0, 8) + '01')
  const [hasta, setHasta] = useState(today())
  const [grupo, setGrupo] = useState<keyof typeof dimensiones>('motivo')
  const valido = desde && hasta && desde <= hasta
  const q = useApiQuery<Reporte>(canSeeReportes && valido ? '/api/ventas/anulaciones?desde=' + desde + '&hasta=' + hasta : null)
  if (!canSeeReportes) return <p>Solo administración puede consultar los reportes.</p>
  const r = q.data
  const filas = r?.items ?? []
  const agrupadas = new Map<string, Fila[]>()
  const stock = new Map<string, number[]>()
  for (const f of filas) {
    const nombre = f[grupo]
    if (!agrupadas.has(nombre)) agrupadas.set(nombre, [])
    agrupadas.get(nombre)!.push(f)
    for (const l of f.lineas) {
      const s = stock.get(l.unidad) ?? [0, 0, 0]
      stock.set(l.unidad, [s[0] + l.reingresado, s[1] + l.perdido, s[2] + l.pendiente])
    }
  }
  const suma = (items: Fila[]) => formatPesoFiscal(items.reduce((s, f) => s + f.total, 0))
  return <main className="space-y-5">
    <h1 className="text-2xl font-bold">Reportes · Anulaciones de ventas</h1>
    <div className="flex flex-wrap gap-4 text-sm">
      <label>Desde <input type="date" className="rounded-lg border p-2" value={desde} onChange={e => setDesde(e.target.value)} /></label>
      <label>Hasta <input type="date" className="rounded-lg border p-2" value={hasta} onChange={e => setHasta(e.target.value)} /></label>
      <button onClick={q.retry} className="underline">Actualizar</button>
    </div>
    {!valido && <p>Revisá las fechas del período.</p>}
    <QueryState {...q} />
    {r && <>
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {Object.entries({ Anulaciones: filas.length, 'Importe original': suma(filas), 'Saldo liberado': formatPesoFiscal(filas.reduce((s,f) => s + f.liberado, 0)), 'Pendientes fiscales': filas.filter(f => !['NC autorizada', 'Sin NC pendiente', 'NC externa'].includes(f.fiscal)).length }).map(([k,v]) => <div key={k} className="rounded-xl border bg-white p-4"><p className="text-sm text-slate-600">{k}</p><strong className="text-xl">{v}</strong></div>)}
      </div>
      <p>De las {r.registradas} ventas registradas en el período, {r.anuladasAlCierre} estaban anuladas al cierre {r.registradas > 0 && '(' + (100 * r.anuladasAlCierre / r.registradas).toFixed(1) + '%)'}.</p>
      {[...stock].map(([u,s]) => <p key={u}>Mercadería ({u}) · Recuperada {s[0].toFixed(2)} · Pérdida {s[1].toFixed(2)} · Pendiente {s[2].toFixed(2)}</p>)}
      <section className="space-y-3 rounded-xl border bg-white p-4">
        <label>Anulaciones del período por <select className="rounded border p-2" value={grupo} onChange={e => setGrupo(e.target.value as keyof typeof dimensiones)}>{Object.entries(dimensiones).map(([k,v]) => <option key={k} value={k}>{v}</option>)}</select></label>
        {!filas.length && <p>Sin anulaciones en estas fechas.</p>}
        {[...agrupadas].map(([k, items]) => <details key={k} className="border-t py-2" open>
          <summary className="cursor-pointer font-semibold">{k} · {items.length} · {suma(items)}</summary>
          {items.map(f => <Link key={f.id} href={'/interno/ventas/' + f.id} className="block py-2 text-sm hover:underline">{new Date(f.anuladaEn).toLocaleDateString('es-AR', { timeZone: 'America/Argentina/Buenos_Aires' })} · {f.nroRemito} · {f.cliente} · {formatPesoFiscal(f.total)} · {f.motivo} · {f.fiscal}</Link>)}
        </details>)}
      </section>
    </>}
  </main>
}
