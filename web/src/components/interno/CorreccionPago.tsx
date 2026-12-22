'use client'
import { useRef, useState } from 'react'
import { useData } from '@/contexts/DataContext'
import { api } from '@/lib/api'
import { dinero, distribucionValida, PagoCliente, PreviewPago } from '@/lib/cobranzas'
import { formatFecha } from '@/lib/format'
import { useAvisosPago } from './AvisosPago'
import { QueryState, useApiQuery } from './QueryState'

export function CorreccionPago({ pago, actualizar }: { pago: PagoCliente; actualizar: () => void }) {
  const [accion, elegir] = useState<'anular' | 'redistribuir' | null>(null)
  const [motivo, indicar] = useState('')
  const [montos, editar] = useState<Record<string, string>>({})
  const [error, informar] = useState('')
  const [ocupado, bloquear] = useState(false)
  const [incierto, reintentar] = useState(false)
  const id = useRef('')
  const { refrescarCobros } = useData()
  const avisos = useAvisosPago()
  const base = '/api/cobranzas/pagos/' + pago.id
  const consulta = useApiQuery<PreviewPago & { redistribuible: boolean }>(accion ? base + '/correccion' : null)
  const baja = accion === 'anular'
  const filas = (consulta.data?.deudas ?? []).map(d => ({ ...d, previo: d.aplicar,
    aplicar: baja ? 0 : Number(montos[d.cobranzaId] ?? d.aplicar) }))
  const total = filas.reduce((n,d) => n + Math.round(d.aplicar * 100), 0) / 100
  const valido = motivo.trim() && (baja || (consulta.data?.redistribuible && total <= pago.monto &&
    filas.some(d => d.previo !== d.aplicar) && (filas.every(d => d.aplicar === 0) || distribucionValida(filas, total))))

  function iniciar(tipo: typeof accion) {
    elegir(tipo); editar({}); indicar(''); informar(''); reintentar(false)
    id.current = crypto.randomUUID()
  }
  async function guardar() {
    if (!consulta.data || !valido || ocupado) return
    bloquear(true); informar('')
    try {
      if (!incierto) {
        if (!baja && !await avisos.verificarAnticipo(filas)) return
        if (!window.confirm(baja ? '¿Anular el ingreso de ' + dinero(pago.monto) + ' y revertir todas sus imputaciones?' : '¿Confirmar la nueva distribución del pago?')) return
      }
      await api.post(base + '/' + accion, { operacionId: id.current, motivo: motivo.trim(), version: consulta.data.version,
        imputaciones: filas.filter(d => d.aplicar > 0).map(d => ({ cobranzaId: d.cobranzaId, monto: d.aplicar })) })
      iniciar(null); actualizar()
      await refrescarCobros().catch(() => informar('Corrección guardada. Actualizá la pantalla para ver las ventas.'))
    } catch (e) {
      const status = (e as { status?: number }).status
      reintentar(!status || status >= 500)
      informar(e instanceof Error ? e.message : 'No se pudo confirmar la corrección.')
    } finally { bloquear(false) }
  }

  return <section className="my-5 space-y-3 rounded-xl border p-4">
    {avisos.dialogo}
    {pago.anuladoEn && <strong className="text-red-700">Pago anulado · Sin efecto en ingresos ni saldos</strong>}
    {pago.duplicadoConfirmado && <p>Se revisaron coincidencias y se confirmó un ingreso distinto.</p>}
    {pago.correcciones?.map(c => <p key={c.creado} className="text-sm">
      {c.anulacion ? 'Anulación' : 'Redistribución'} · {new Date(c.creado).toLocaleString('es-AR')} · {c.usuario} · {c.motivo}
    </p>)}
    {!pago.anuladoEn && !accion && <div className="flex flex-wrap gap-3">
      <button className="rounded-lg border p-3 text-blue-800" onClick={() => iniciar('redistribuir')}>Redistribuir pago</button>
      <button className="rounded-lg border p-3 text-red-700" onClick={() => iniciar('anular')}>Anular pago</button>
    </div>}
    {accion && <><QueryState loading={consulta.loading} error={consulta.error} retry={consulta.retry}>
      <h3 className="font-semibold">{baja ? 'Anular pago' : 'Redistribuir pago'}</h3>
      <p>{baja ? 'Se descontarán ' + dinero(pago.monto) + ' de los ingresos. Se conservarán los comprobantes.' :
        'El ingreso se conserva. Saldo a favor de este pago después del cambio ' + dinero(pago.monto - total)}</p>
      {!baja && !consulta.data?.redistribuible && <p role="alert">Hay deudas fuera de la cuenta vigente. Revisá el grupo o los créditos asociados.</p>}
      <fieldset disabled={ocupado || incierto} className="space-y-3">
        {filas.filter(d => !baja || d.previo > 0).map(d => <div className="border-t py-2" key={d.cobranzaId}>
          <p>{d.clienteNombre} · {d.nroRemito || d.nroFactura || 'Deuda manual'} · Operación {formatFecha(d.fechaOperacion)} · Vence {formatFecha(d.vencimiento)}</p>
          <p>Aplicado antes {dinero(d.previo)} · Deuda resultante <b>{dinero(d.saldo - d.aplicar)}</b></p>
          {!baja && <label>Aplicar <input className="rounded border p-2" type="number" step="0.01" min="0" max={d.saldo}
            value={montos[d.cobranzaId] ?? d.previo} onChange={e => editar({ ...montos, [d.cobranzaId]: e.target.value })} /></label>}
        </div>)}
        <label className="block">Motivo obligatorio<textarea className="block w-full rounded border p-2" maxLength={500} value={motivo} onChange={e => indicar(e.target.value)} /></label>
      </fieldset>
      <button disabled={!valido || ocupado} onClick={guardar} className="mr-4 rounded-lg bg-blue-800 p-3 text-white disabled:opacity-50">
        {incierto ? 'Reintentar confirmación' : baja ? 'Confirmar anulación' : 'Confirmar distribución'}
      </button>
    </QueryState>
    <button disabled={ocupado} onClick={() => iniciar(null)}>Cancelar</button></>}
    {error && <p role="alert" className="text-red-700">{error}</p>}
  </section>
}

export function ArchivosRecepcion({ id }: { id: string }) {
  const base = '/api/recepciones-pago/' + id + '/archivos'
  const consulta = useApiQuery<{ id: string }[]>(base)
  const [error, informar] = useState('')
  async function descargar(archivo: string) {
    try {
      const f = await api.get<{ contentType: string; contenidoBase64: string }>(base + '/' + archivo)
      const link = document.createElement('a')
      link.href = 'data:' + f.contentType + ';base64,' + f.contenidoBase64
      link.download = 'recepcion-' + archivo + '.' + f.contentType.split('/')[1]
      link.click()
    } catch { informar('No se pudo descargar el archivo de recepción.') }
  }
  return <QueryState loading={consulta.loading} error={consulta.error} retry={consulta.retry}>
    {consulta.data?.map((a, i) => <button key={a.id} onClick={() => descargar(a.id)} className="block py-2 text-blue-800 underline">Descargar archivo de Recepción {i + 1}</button>)}
    {error && <p role="alert">{error}</p>}
  </QueryState>
}
