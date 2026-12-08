'use client'
import { useState } from 'react'
import { useSearchParams } from 'next/navigation'
import { useData } from '@/contexts/DataContext'
import { markWorkSaved } from '@/lib/workNavigation'
import { WorkPage, useWorkReturn } from './WorkPage'
import { CobranzaForm } from './CobranzaForm'
export default function CobranzaPage() {
  const params = useSearchParams(); const id = params.get('compromisoId'); const { data } = useData()
  const initial = data.cobranzas.find(c => c.id === id); const [busy, setBusy] = useState(false)
  const { back } = useWorkReturn('/interno/cobranzas')
  return <WorkPage title={id ? 'Cobrar compromiso' : 'Nueva cobranza'} fallback="/interno/cobranzas" editable busy={busy}>
    {id && !initial ? <p role="alert">No se encontró el compromiso.</p> : <CobranzaForm key={id || 'nuevo'} initial={initial} onBusy={setBusy} onDone={() => { markWorkSaved(); back() }} />}
  </WorkPage>
}
