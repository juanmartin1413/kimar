'use client'

import { useEffect, useState } from 'react'
import { api } from '@/lib/api'
import { EmisorFiscal } from '@/lib/facturacion'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'

interface Perfil { emisorId: string; ambiente: string; emisor: EmisorFiscal | null; error: string | null }
interface Configuracion { emisorId: string; ambiente: string; version: string; perfiles: Perfil[] }
const button = 'rounded-lg border border-slate-300 px-4 py-2 text-sm font-semibold disabled:opacity-50'

export function ConfiguracionFacturacion() {
  const [config, setConfig] = useState<Configuracion | null>(null)
  const [ambiente, setAmbiente] = useState('homologation')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [message, setMessage] = useState('')
  const [confirm, setConfirm] = useState(false)
  const [acknowledged, setAcknowledged] = useState(false)
  function apply(c: Configuracion) { setConfig(c); setAmbiente(c.ambiente) }
  async function load() {
    setBusy(true); setError(''); setMessage('')
    try { apply(await api.get<Configuracion>('/api/configuracion/facturacion')) }
    catch (e) { setError(e instanceof Error ? e.message : 'No se pudo cargar la configuración.') }
    finally { setBusy(false) }
  }
  useEffect(() => {
    let active = true
    api.get<Configuracion>('/api/configuracion/facturacion').then(c => { if (active) apply(c) }).catch(e => { if (active) setError(e.message) })
    return () => { active = false }
  }, [])
  const perfil = config?.perfiles.find(p => p.ambiente === ambiente)
  const changed = config && config.ambiente !== ambiente
  async function save() {
    if (!config || !perfil?.emisor || busy) return
    setBusy(true); setError(''); setMessage('')
    try {
      apply(await api.put<Configuracion>('/api/configuracion/facturacion', {
        ambiente, version: config.version, cuitConfirmado: perfil.emisor.cuit,
        puntoVentaConfirmado: perfil.emisor.puntoVenta, confirmarProduccion: acknowledged,
      }))
      setConfirm(false); setAcknowledged(false)
      setMessage('Modo de facturación de la SAS guardado.')
    } catch (e) { setConfirm(false); setError(e instanceof Error ? e.message : 'No se pudo guardar. Actualizá para verificar el modo vigente.') }
    finally { setBusy(false) }
  }
  return <section className="space-y-4 rounded-xl border bg-white p-5 shadow-sm">
    <div className="flex flex-wrap items-center justify-between gap-3"><h2 className="font-bold">Facturación ARCA</h2><button className={button} disabled={busy} onClick={load}>Actualizar configuración</button></div>
    {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-sm text-red-800">{error}</p>}
    {message && <p role="status" className="rounded-lg bg-green-50 p-3 text-sm text-green-800">{message}</p>}
    {!config ? <p>{error ? 'Reintentá con Actualizar configuración.' : 'Cargando configuración fiscal…'}</p> : <>
      <p className={`rounded-lg p-3 text-sm font-semibold ${config.ambiente === 'production' ? 'bg-amber-50 text-amber-900' : 'bg-blue-50 text-blue-900'}`}>Modo vigente: {config.ambiente === 'production' ? 'Producción — comprobantes reales' : 'Homologación — pruebas'}</p>
      <p className="text-sm">El emisor es siempre la SAS. El switch cambia únicamente entre pruebas y producción.</p>
      <div className="flex items-center gap-3"><button type="button" role="switch" aria-checked={ambiente === 'production'} aria-label="Facturación real" disabled={busy} className={`relative h-7 w-12 rounded-full transition-colors disabled:opacity-50 ${ambiente === 'production' ? 'bg-amber-600' : 'bg-slate-400'}`} onClick={() => { setAmbiente(a => a === 'production' ? 'homologation' : 'production'); setMessage('') }}><span className={`absolute top-1 h-5 w-5 rounded-full bg-white transition-all ${ambiente === 'production' ? 'left-6' : 'left-1'}`} /></button><span className="text-sm font-semibold">{ambiente === 'production' ? 'Facturación real' : 'Homologación / pruebas'}</span></div>
      {perfil?.emisor && <div className="rounded-lg border p-3 text-sm"><p className="font-semibold">{perfil.emisor.razonSocial}</p><p>CUIT {perfil.emisor.cuit} · Punto de venta {String(perfil.emisor.puntoVenta).padStart(5, '0')}</p><p>{perfil.emisor.domicilio}</p></div>}
      {perfil?.error && <p role="alert" className="rounded-lg bg-amber-50 p-3 text-sm text-amber-900">{perfil.error} Completá los datos y credenciales de este perfil en el backend antes de activarlo.</p>}
      <p className="text-sm text-slate-600">El cambio se guarda para todo el sistema. En homologación, las facturas no tienen validez fiscal, pero las ventas igualmente afectan stock y cuenta corriente.</p>
      <p className="text-xs text-slate-500">Al guardar se verifica el acceso a ARCA con consultas de numeración, sin emitir comprobantes. La habilitación fiscal y el punto de venta deben estar preparados previamente en ARCA.</p>
      {changed && <p className="text-sm font-medium text-amber-800">Hay cambios sin guardar.</p>}
      <button className="rounded-lg bg-blue-700 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50" disabled={busy || !changed || !perfil?.emisor || !!perfil.error} onClick={() => { setAcknowledged(false); setConfirm(true) }}>Guardar modo</button>
    </>}
    <Dialog open={confirm} onOpenChange={v => { if (!busy) setConfirm(v) }}><DialogContent>
      <DialogTitle>Confirmar configuración de facturación</DialogTitle>
      <p>{perfil?.emisor?.razonSocial} · CUIT {perfil?.emisor?.cuit} · Punto de venta {perfil?.emisor?.puntoVenta}</p>
      <p className="font-semibold">{ambiente === 'production' ? 'Las nuevas facturas tendrán validez fiscal real.' : 'Las nuevas facturas se emitirán en homologación, sin validez fiscal.'}</p>
      {ambiente === 'production' && <label className="flex items-start gap-2 text-sm"><input type="checkbox" checked={acknowledged} disabled={busy} onChange={e => setAcknowledged(e.target.checked)} />Confirmo el CUIT y punto de venta, y que este emisor está habilitado para facturas A comunes. Quiero activar la facturación real.</label>}
      <p className="text-sm">El modo se aplica a las nuevas solicitudes de la SAS. Las que ya están en proceso mantienen su ambiente.</p>
      <div className="flex gap-3"><button className={button} disabled={busy} onClick={() => setConfirm(false)}>Cancelar</button><button className={button} disabled={busy || (ambiente === 'production' && !acknowledged)} onClick={save}>{busy ? 'Verificando acceso a ARCA…' : 'Confirmar cambio'}</button></div>
    </DialogContent></Dialog>
  </section>
}
