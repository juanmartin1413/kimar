'use client'

import { FormEvent, useEffect, useRef, useState } from 'react'
import { api } from '@/lib/api'
import { ComprobanteFiscal } from '@/lib/facturacion'
import { QueryState, useApiQuery } from './QueryState'

interface Envio {
  id: string
  email?: string
  estado: string
  intentoAutomatico?: number
  programado: string
  procesado?: string
}

const fecha = (valor: string) => new Date(valor).toLocaleString('es-AR', { timeZone: 'America/Argentina/Buenos_Aires' })

function descripcion(e: Envio, tipo: string) {
  const auto = !!e.intentoAutomatico
  const destino = e.email ? ' a ' + e.email : ''
  switch (e.estado) {
    case 'pendiente':
      if (auto && e.intentoAutomatico! > 1) return `Próximo reintento${destino} el ${fecha(e.programado)}.`
      return `Envío ${auto ? 'automático' : 'manual'} pendiente${destino}.`
    case 'enviado': return `Enviada ${auto ? 'automáticamente' : 'manualmente'}${destino} el ${fecha(e.procesado!)}.`
    case 'sin_email': return 'No se envió automáticamente porque el cliente no tiene un email registrado.'
    case 'en_curso': return `Envío ${auto ? 'automático' : 'manual'} en curso${destino}.`
    case 'pausado': return 'El reintento automático está en pausa mientras se procesa el envío manual.'
    case 'sin_confirmar': return `Envío${destino} sin confirmar. Revisá la carpeta Enviados de Comprobantes antes de enviar otra copia.`
    case 'cancelado': return 'Se canceló el envío automático al procesar el envío manual.'
    default: return e.intentoAutomatico === 4
      ? `No pudimos enviar la ${tipo}${destino} después de 4 intentos. Podés enviarla desde acá.`
      : `Falló el envío ${auto ? 'automático' : 'manual'}${destino} el ${fecha(e.procesado!)}.`
  }
}

export function EnviosComprobante({ c }: { c: ComprobanteFiscal }) {
  const url = '/api/facturacion/' + c.id + '/envios'
  const [version, refresh] = useState(0)
  const query = useApiQuery<{ email?: string; pdfDisponible: boolean; historial: Envio[] }>(url, version)
  const [paso, setPaso] = useState<'cerrado' | 'confirmar' | 'email'>('cerrado')
  const [previo, setPrevio] = useState<Envio>()
  const [email, setEmail] = useState('')
  const [solicitud, setSolicitud] = useState('')
  const [ocupado, setOcupado] = useState(false)
  const enviando = useRef(false)
  const [error, setError] = useState('')
  const tipo = c.tipo === 3 ? 'nota de crédito' : 'factura'
  const datos = query.data
  const ultimo = datos?.historial.find(e => ['enviado', 'sin_confirmar'].includes(e.estado))
  useEffect(() => {
    const timer = window.setInterval(() => refresh(v => v + 1), 10000)
    return () => window.clearInterval(timer)
  }, [])

  function abrir() {
    setError('')
    setPrevio(ultimo)
    setEmail(datos?.email || '')
    setSolicitud(crypto.randomUUID())
    setPaso(ultimo ? 'confirmar' : 'email')
  }

  async function enviar(event: FormEvent) {
    event.preventDefault()
    if (enviando.current) return
    enviando.current = true
    setOcupado(true)
    setError('')
    try {
      await api.post(url, { solicitudId: solicitud, email: email.trim(), confirmado: previo?.id })
      setPaso('cerrado')
    } catch (e) {
      const failure = e as Error & { status?: number }
      setError(failure.message)
      if (failure.status === 409) setPaso('cerrado')
    } finally {
      refresh(v => v + 1)
      enviando.current = false
      setOcupado(false)
    }
  }

  return <section className="space-y-3 rounded-lg border p-4">
    <h2 className="font-semibold">Envíos por email</h2>
    <QueryState loading={!datos && query.loading} error={query.error} retry={query.retry}>
      {datos && <>
        {datos.historial.length ? <ul className="space-y-1 text-sm" aria-live="polite">{datos.historial.map(e =>
          <li key={e.id}>{descripcion(e, tipo)}</li>)}</ul> : <p>Sin envíos registrados en Kimar.</p>}
        {paso === 'cerrado' && datos.pdfDisponible && <button type="button" className="rounded border px-3 py-2"
          disabled={query.loading || datos.historial.some(e => e.estado === 'en_curso' || (e.estado === 'pendiente' && !e.intentoAutomatico))}
          onClick={abrir}>Enviar {tipo} por email</button>}
        {paso === 'confirmar' && previo && <div className="space-y-2">
          <p>{previo.estado === 'enviado'
            ? `Ya enviamos esta ${tipo} de ${c.datos.receptor.razonSocial} a ${previo.email}. ¿Querés enviar otra copia?`
            : `El envío a ${previo.email} quedó sin confirmar. ¿Revisaste Enviados y querés enviar otra copia?`}</p>
          <button type="button" className="mr-4 underline" onClick={() => setPaso('cerrado')}>Cancelar</button>
          <button type="button" className="rounded border px-3 py-2" onClick={() => setPaso('email')}>Sí, enviar otra copia</button>
        </div>}
        {paso === 'email' && <form onSubmit={enviar} className="flex flex-wrap items-end gap-3">
          <label>Email del destinatario<input type="email" required autoFocus maxLength={254} value={email} disabled={ocupado}
            className="block rounded border px-3 py-2" onChange={e => setEmail(e.target.value)} /></label>
          <button className="rounded border px-3 py-2" disabled={ocupado}>Enviar</button>
          <button type="button" className="underline" disabled={ocupado} onClick={() => setPaso('cerrado')}>Cancelar</button>
        </form>}
      </>}
    </QueryState>
    {error && <p role="alert">{error}</p>}
  </section>
}
