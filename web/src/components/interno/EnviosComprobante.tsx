'use client'

import { Mail, Send, Check, Clock, CircleAlert } from 'lucide-react'
import { FormEvent, useEffect, useRef, useState } from 'react'
import { notificar } from '@/lib/notificaciones'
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

export interface ResumenEnvio {
  automaticoEnviado: boolean
  ultimo: Pick<Envio, 'estado' | 'email' | 'intentoAutomatico'>
}

const botonBase = 'inline-flex min-h-10 items-center justify-center gap-2 rounded-lg px-4 py-2 text-sm font-semibold transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600 disabled:cursor-not-allowed disabled:opacity-60'
const primario = botonBase + ' bg-blue-700 text-white shadow-sm hover:bg-blue-800'
const secundario = botonBase + ' border border-slate-300 bg-white text-slate-700 hover:bg-slate-50'

export function BotonCorreo({ tipo, onClick, disabled, abierto }: { tipo: number; onClick: () => void; disabled?: boolean; abierto?: boolean }) {
  return <button type="button" onClick={onClick} disabled={disabled} aria-expanded={abierto}
    className={botonBase + ' border border-blue-200 bg-blue-50 text-blue-800 hover:border-blue-400 hover:bg-blue-100'}>
    <Mail size={16} aria-hidden="true" />Enviar {tipo === 3 ? 'nota de crédito' : 'factura'} por email
  </button>
}

export function EstadoCorreo({ resumen }: { resumen?: ResumenEnvio }) {
  const intento = resumen?.ultimo
  let texto = 'Email sin envío registrado'
  let color = 'bg-slate-100 text-slate-600'
  let Icono = Mail
  if (intento?.estado === 'enviado') {
    texto = intento.intentoAutomatico ? 'Email enviado automáticamente' : 'Email enviado manualmente'
    color = 'bg-emerald-50 text-emerald-800'
    Icono = Check
  } else if (intento?.estado === 'sin_email') {
    texto = 'Sin email registrado al emitir'
  } else if (intento?.estado === 'en_curso' || intento?.estado === 'pendiente') {
    texto = intento.estado === 'en_curso' ? 'Enviando email' : (intento.intentoAutomatico ?? 0) > 1 ? 'Reintento de email pendiente' : 'Email pendiente'
    color = 'bg-amber-50 text-amber-900'
    Icono = Clock
  } else if (intento?.estado === 'fallido' || intento?.estado === 'sin_confirmar') {
    texto = intento.estado === 'fallido' ? 'Falló el envío por email' : 'Envío de email sin confirmar'
    color = 'bg-red-50 text-red-800'
    Icono = CircleAlert
  }
  return <div className="flex max-w-full flex-wrap items-center gap-2">
    <span title={intento?.email || undefined} className={'inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-semibold ' + color}>
      <Icono size={14} aria-hidden="true" />{texto}
    </span>
    {resumen?.automaticoEnviado && !(intento?.estado === 'enviado' && intento.intentoAutomatico) &&
      <span className="text-xs font-medium text-emerald-800">Original enviado automáticamente</span>}
  </div>
}

interface DatosCorreo { email?: string; pdfDisponible: boolean; permiteCbu: boolean; historial: Envio[] }

function FormularioCorreo({ c, datos, cerrar, enviado }: { c: ComprobanteFiscal; datos: DatosCorreo; cerrar: () => void; enviado: () => void }) {
  const [previo] = useState(() => datos.historial.find(e => ['enviado', 'sin_confirmar'].includes(e.estado)))
  const [confirmado, confirmar] = useState(!previo)
  const [email, setEmail] = useState(datos.email || '')
  const [incluirCbu, setIncluirCbu] = useState(true)
  const [solicitud] = useState(() => crypto.randomUUID())
  const [ocupado, setOcupado] = useState(false)
  const enviando = useRef(false)
  const [error, setError] = useState('')
  const tipo = c.tipo === 3 ? 'nota de crédito' : 'factura'

  async function enviar(event: FormEvent) {
    event.preventDefault()
    if (enviando.current) return
    enviando.current = true
    setOcupado(true)
    setError('')
    try {
      await api.post('/api/facturacion/' + c.id + '/envios', { solicitudId: solicitud, email: email.trim(), confirmado: previo?.id, incluirCbu })
      enviado()
    } catch (e) {
      const failure = e as Error & { status?: number }
      if (failure.status === 409) {
        notificar(failure.message, 'warning')
        cerrar()
      } else setError(failure.message)
    } finally {
      enviando.current = false
      setOcupado(false)
    }
  }
  return <div className="rounded-xl border border-blue-100 bg-blue-50/50 p-4">
    {previo && !confirmado ? <div className="space-y-3">
      <p className="break-words text-sm text-slate-800">{previo.estado === 'enviado'
        ? `Ya enviamos esta ${tipo} de ${c.datos.receptor.razonSocial} a ${previo.email}. ¿Querés enviar otra copia?`
        : `El envío a ${previo.email} quedó sin confirmar. ¿Revisaste Enviados y querés enviar otra copia?`}</p>
      <div className="flex flex-wrap gap-2"><button type="button" className={primario} onClick={() => confirmar(true)}>Sí, enviar otra copia</button>
        <button type="button" className={secundario} onClick={cerrar}>Cancelar</button></div>
    </div> : <form onSubmit={enviar} className="flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-end">
      <label className="min-w-0 flex-1 text-sm font-semibold text-slate-800">Destinatarios
        <span className="block text-xs font-normal text-slate-600">Para enviar a varias personas, separá los correos con comas. Todos verán las direcciones.</span>
        <input type="email" multiple required autoFocus value={email} disabled={ocupado} placeholder="compras@empresa.com, pagos@empresa.com"
          className="mt-1.5 block min-h-11 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 font-normal text-slate-900 placeholder:text-slate-500 focus:border-blue-600 focus:outline-2 focus:outline-blue-600"
          onChange={e => setEmail(e.target.value)} />
      </label>
      <div className="flex gap-2"><button type="submit" className={primario + ' min-h-11 flex-1'} disabled={ocupado}><Send size={16} aria-hidden="true" />{ocupado ? 'Enviando…' : 'Enviar'}</button>
        <button type="button" className={secundario + ' min-h-11'} disabled={ocupado} onClick={cerrar}>Cancelar</button></div>
      {datos.permiteCbu && <label className="flex w-full items-center gap-2 text-sm font-medium text-slate-800">
        <input type="checkbox" className="size-4 accent-blue-700" checked={incluirCbu} disabled={ocupado}
          onChange={e => setIncluirCbu(e.target.checked)} />
        Adjuntar constancia de CBU
      </label>}
    </form>}
    {error && <p role="alert" className="mt-2 text-sm text-red-800">{error}</p>}
  </div>
}

export function EnviosComprobante({ c, enFila }: { c: ComprobanteFiscal; enFila?: () => void }) {
  const [version, refresh] = useState(0)
  const query = useApiQuery<DatosCorreo>('/api/facturacion/' + c.id + '/envios', version)
  const [abierto, abrir] = useState(!!enFila)
  useEffect(() => {
    if (enFila) return
    const timer = window.setInterval(() => refresh(v => v + 1), 10000)
    return () => window.clearInterval(timer)
  }, [enFila])
  const datos = query.data
  function cerrar() {
    abrir(false)
    if (enFila) enFila()
    else refresh(v => v + 1)
  }
  const enCurso = datos?.historial.some(e => e.estado === 'en_curso' || (e.estado === 'pendiente' && !e.intentoAutomatico))
  return <section className={enFila ? 'min-w-0' : 'space-y-3 rounded-xl border border-slate-200 bg-white p-4'}>
    {!enFila && <h2 className="font-semibold">Envíos por email</h2>}
    <QueryState loading={!datos && query.loading} error={query.error} retry={query.retry}>
      {datos && <>
        {!enFila && (datos.historial.length ? <ul className="space-y-1 break-words text-sm" aria-live="polite">{datos.historial.map(e =>
          <li key={e.id}>{descripcion(e, c.tipo === 3 ? 'nota de crédito' : 'factura')}</li>)}</ul> : <p className="text-sm text-slate-600">Sin envíos registrados en Kimar.</p>)}
        {!abierto && datos.pdfDisponible && <BotonCorreo tipo={c.tipo} disabled={enCurso} onClick={() => abrir(true)} />}
        {abierto && (enCurso || !datos.pdfDisponible ? <p role="status" className="text-sm text-slate-700">{enCurso ? 'Ya hay un envío en curso.' : 'El PDF todavía no está disponible.'}</p>
          : <FormularioCorreo c={c} datos={datos} cerrar={cerrar} enviado={() => { notificar('Envío solicitado.'); cerrar() }} />)}
      </>}
    </QueryState>
  </section>
}
