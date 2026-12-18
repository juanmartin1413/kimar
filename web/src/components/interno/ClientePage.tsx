'use client'
import { useState } from 'react'
import { useParams } from 'next/navigation'
import { useData } from '@/contexts/DataContext'
import ClienteForm from './ClienteForm'
import { WorkPage, useWorkReturn } from './WorkPage'
export default function ClientePage() {
  const [busy, setBusy] = useState(false)
  const { id } = useParams<{ id?: string }>(); const { data } = useData(); const { back } = useWorkReturn('/interno/clientes')
  const cliente = data.clientes.find(c => c.id === id)
  return <WorkPage title={id ? 'Editar cliente' : 'Nuevo cliente'} fallback="/interno/clientes" permiso="clientes" editable busy={busy}>
    {id && !cliente ? <p role="alert">No se encontr? el cliente.</p> : <ClienteForm key={id || 'nuevo'} initial={cliente} vendedores={data.vendedores} onBusy={setBusy} onSave={back} onCancel={back} />}
  </WorkPage>
}
