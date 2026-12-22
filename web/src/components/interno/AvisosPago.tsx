'use client'
import { useRef, useState } from 'react'
import { api } from '@/lib/api'
import { DeudaPago, dinero } from '@/lib/cobranzas'
import { formatFecha } from '@/lib/format'

type Coincidencia = { id: string; fecha: string; usuario: string }
type Ingreso = { clienteId?: string; grupoId?: string; fecha: string; monto: number; formaPago: string }

export function useAvisosPago() {
  const modal = useRef<HTMLDialogElement>(null)
  const resolver = useRef<(aceptar: boolean) => void>(() => {})
  const [aviso, setAviso] = useState({ texto: '', accion: '', pagos: [] as Coincidencia[] })

  function preguntar(texto: string, accion: string, pagos: Coincidencia[] = []) {
    setAviso({ texto, accion, pagos })
    return new Promise<boolean>(resolve => {
      resolver.current = resolve
      modal.current?.showModal()
    })
  }

  async function verificarIngreso(ingreso: Ingreso) {
    const params = new URLSearchParams({ fecha: ingreso.fecha, monto: String(ingreso.monto), formaPago: ingreso.formaPago })
    if (ingreso.grupoId) params.set('grupoId', ingreso.grupoId)
    else params.set('clienteId', ingreso.clienteId ?? '')
    const pagos = await api.get<Coincidencia[]>('/api/cobranzas/coincidencias?' + params)
    if (!pagos.length) return []
    const ok = await preguntar('Posible pago duplicado. Ya hay ingresos de ' + dinero(ingreso.monto) +
      ' por ' + ingreso.formaPago + ' para esta cuenta en fechas cercanas.', 'Confirmar que es otro pago', pagos)
    return ok ? pagos.map(p => p.id) : null
  }

  async function verificarAnticipo(deudas: DeudaPago[]) {
    const anticipos = deudas.filter(d => d.sinEntregar && d.aplicar > 0)
    if (!anticipos.length) return true
    const anteriores = anticipos.some(a => deudas.some(d => d.fechaOperacion < a.fechaOperacion && d.saldo > d.aplicar))
    return preguntar('Hay ventas sin entregar.\n' + anticipos.map(d =>
      'Remito ' + d.nroRemito + ' · entrega ' + formatFecha(d.fechaOperacion) + ' · ' + dinero(d.aplicar)
    ).join('\n') + (anteriores ? '\nQuedarán deudas anteriores pendientes.' : ''), 'Confirmar anticipo')
  }

  const dialogo = <dialog ref={modal} aria-label="Verificar pago" onCancel={() => resolver.current(false)}
    className="m-auto max-w-md rounded-xl p-6 shadow-xl backdrop:bg-black/50">
    <p className="whitespace-pre-line font-semibold text-amber-900">{aviso.texto}</p>
    {aviso.pagos.map(p => <p key={p.id} className="my-3">{formatFecha(p.fecha)} · {p.usuario}{' '}
      <a className="text-blue-800 underline" target="_blank" rel="noopener" href={'/interno/cobranzas/pagos/' + p.id}>Ver comprobantes</a></p>)}
    <div className="mt-5 flex flex-wrap justify-end gap-3">
      <button type="button" onClick={() => { modal.current?.close(); resolver.current(false) }}>{aviso.pagos.length ? 'Cancelar' : 'Revisar distribución'}</button>
      <button type="button" className="rounded-lg bg-blue-800 p-3 text-white" onClick={() => { modal.current?.close(); resolver.current(true) }}>{aviso.accion}</button>
    </div>
  </dialog>
  return { dialogo, verificarIngreso, verificarAnticipo }
}
