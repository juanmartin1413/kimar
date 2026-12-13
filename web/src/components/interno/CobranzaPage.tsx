'use client'
import { useState } from 'react'
import { useSearchParams } from 'next/navigation'
import { useData } from '@/contexts/DataContext'
import { markWorkSaved } from '@/lib/workNavigation'
import { WorkPage, useWorkReturn } from './WorkPage'
import { useApiQuery, QueryState } from './QueryState'
import { CobranzaForm, PagoDistribuir } from './CobranzaForm'
export default function CobranzaPage() {
  const params = useSearchParams(); const pagoId=params.get('pagoId'); const pago=useApiQuery<PagoDistribuir>(pagoId ? '/api/saldos-cliente/'+pagoId : null); const id = params.get('compromisoId'); const { data } = useData()
  const initial = data.cobranzas.find(c => c.id === id); const [busy, setBusy] = useState(false)
  const { back } = useWorkReturn('/interno/cobranzas')
  return <WorkPage title={pagoId ? 'Distribuir pago' : id ? 'Cobrar compromiso' : 'Nueva cobranza'} fallback="/interno/cobranzas" editable busy={busy}>
    {pagoId ? <QueryState loading={pago.loading} error={pago.error} retry={pago.retry}>{pago.data && <CobranzaForm key={pagoId} pago={pago.data} onBusy={setBusy} onDone={()=>{markWorkSaved();back()}}/>}</QueryState> : id && !initial ? <p role="alert">No se encontró el compromiso.</p> : <CobranzaForm key={id || 'nuevo'} initial={initial} onBusy={setBusy} onDone={() => { markWorkSaved(); back() }} />}
  </WorkPage>
}
