'use client'

import { Check, Eye, X } from 'lucide-react'
import { PdfButton } from './PdfButton'

const control = 'inline-flex h-11 items-center justify-center gap-2 whitespace-nowrap rounded-lg px-3 text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2 disabled:pointer-events-none disabled:opacity-50'

export function RecepcionAcciones({ busy, documentos, confirmar, anular, enFila = false, onDetalle, onDescargar, onCompartir, onConfirmar, onAnular }: {
  busy: boolean
  documentos: boolean
  confirmar: boolean
  anular: boolean
  enFila?: boolean
  onDetalle?: () => void
  onDescargar: () => void
  onCompartir: () => void
  onConfirmar: () => void
  onAnular: () => void
}) {
  return <div className={enFila ? 'flex items-center gap-2' : 'w-full space-y-2'} role="group" aria-label="Acciones del pago">
    <div className={enFila ? 'flex shrink-0 gap-2' : `grid gap-2 ${onDetalle ? 'grid-cols-[44px_1fr_1fr]' : 'grid-cols-2'}`}>
      {onDetalle && <button type="button" title="Ver detalle" aria-label="Ver detalle" disabled={busy} onClick={onDetalle} className={control+' w-11 shrink-0 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50'}><Eye className="h-4 w-4" aria-hidden="true"/></button>}
      {documentos && <>
        <PdfButton disabled={busy} onClick={onDescargar} className={'h-11 whitespace-nowrap px-3 focus-visible:ring-2 focus-visible:ring-offset-2 '+(enFila ? 'w-auto' : 'w-full')}>Descargar</PdfButton>
        <button type="button" disabled={busy} onClick={onCompartir} title="Compartir PDF por WhatsApp" className={control+' border border-emerald-200 bg-emerald-50 text-emerald-800 hover:bg-emerald-100'}>
          <svg aria-hidden="true" className="h-4 w-4 shrink-0" viewBox="0 0 24 24" fill="currentColor"><path d="M20.5 3.5A11.8 11.8 0 0 0 12 0C5.4 0 0 5.4 0 12c0 2.1.5 4.1 1.6 5.9L0 24l6.3-1.6A12 12 0 0 0 24 12c0-3.2-1.2-6.2-3.5-8.5ZM12 22a10 10 0 0 1-5.1-1.4l-.4-.2-3.7 1 1-3.6-.3-.4A10 10 0 1 1 12 22Zm5.5-7.5c-.3-.2-1.8-.9-2-.9-.3-.1-.5-.2-.7.2-.2.3-.8.9-.9 1-.2.2-.3.2-.6.1-1.6-.8-2.7-1.4-3.8-3.2-.3-.5.3-.5.8-1.5.1-.2 0-.4 0-.6l-.9-2.1c-.2-.6-.5-.5-.7-.5H8c-.3 0-.6.1-.8.4-.3.3-1 1-1 2.5s1 2.8 1.2 3c.1.2 2 3.2 5 4.5 1.9.8 2.6.8 3.6.7.6-.1 1.8-.7 2-1.4.3-.7.3-1.3.2-1.4-.1-.2-.3-.2-.7-.4Z"/></svg>
          <span>Compartir</span>
        </button>
      </>}
    </div>
    {(confirmar || anular) && <div className={enFila ? 'flex shrink-0 gap-2' : 'flex gap-2 border-t border-slate-100 pt-2'}>
      {confirmar && <button type="button" disabled={busy} onClick={onConfirmar} className={control+' flex-1 bg-[#0F3460] text-white shadow-sm hover:bg-[#164a80]'}><Check className="h-4 w-4" aria-hidden="true"/>Confirmar ingreso</button>}
      {anular && <button type="button" disabled={busy} onClick={onAnular} title="Anular pago" className={control+' shrink-0 border border-red-200 bg-red-50 text-red-700 hover:border-red-300 hover:bg-red-100 focus-visible:ring-red-600'}><X className="h-4 w-4" aria-hidden="true"/><span>Anular</span></button>}
    </div>}
  </div>
}

export function RecepcionEstado({ estado }: { estado: string }) {
  const color = estado === 'pendiente' ? 'border-amber-200 bg-amber-50 text-amber-800' : estado === 'confirmado' ? 'border-emerald-200 bg-emerald-50 text-emerald-800' : 'border-slate-200 bg-slate-100 text-slate-600'
  return <span className={'inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-semibold '+color}><span className="h-1.5 w-1.5 rounded-full bg-current"/>{estado === 'pendiente' ? 'Recibido' : estado === 'confirmado' ? 'Confirmado' : 'Anulado'}</span>
}
