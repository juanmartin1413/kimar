'use client'

import { useState } from 'react'
import { Eye } from 'lucide-react'
import { verEstadoCuenta, type EstadoCuenta } from '@/lib/estadoCuentaPdf'
import { PdfButton } from './PdfButton'

export function AccionesEstadoCuenta({ estado }: { estado?: EstadoCuenta }) {
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState('')

  async function abrir(descargar: boolean) {
    if (!estado) return
    setError('')
    try {
      if (!descargar) return verEstadoCuenta(estado)
      setOcupado(true)
      const { descargarEstadoCuenta } = await import('@/lib/descargarEstadoCuenta')
      await descargarEstadoCuenta(estado)
    } catch {
      setError(descargar ? 'No se pudo descargar el PDF. Volvé a intentar.' : 'Permití las ventanas emergentes para ver el estado de cuenta.')
    } finally {
      setOcupado(false)
    }
  }

  return <div className="flex flex-wrap items-center gap-2" role="group" aria-label="Estado de cuenta">
    <PdfButton disabled={!estado || ocupado} onClick={() => abrir(true)}>
      {ocupado ? 'Generando…' : 'Descargar PDF'}
    </PdfButton>
    <button type="button" disabled={!estado} onClick={() => abrir(false)}
      className="inline-flex items-center gap-2 rounded-lg border border-blue-200 bg-blue-50 px-3 py-2 text-sm font-semibold text-blue-800 hover:bg-blue-100 disabled:opacity-50">
      <Eye size={16} aria-hidden="true" />Ver
    </button>
    {error && <p role="alert" className="w-full text-sm">{error}</p>}
  </div>
}
