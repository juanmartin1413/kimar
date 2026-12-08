'use client'
import { useParams } from 'next/navigation'
import { useRef, useState } from 'react'
import { useData } from '@/contexts/DataContext'
import { WorkPage, useWorkReturn } from './WorkPage'
import { markWorkSaved } from '@/lib/workNavigation'
import { CompromisoForm, FormaPagoForm } from './ProveedorPaymentForms'
export default function ProveedorPaymentPage({ condiciones = false }: { condiciones?: boolean }) {
  const { id } = useParams<{ id: string }>(); const { data, addCompromisoProveedor, crearFormaPagoProveedor } = useData()
  const proveedor = data.proveedores.find(p => p.id === id); const { back } = useWorkReturn('/interno/proveedores')
  const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const gate = useRef(false)
  async function save(fn: () => Promise<unknown>) {
    if (gate.current) return
    gate.current = true; setBusy(true); setError('')
    try { await fn(); markWorkSaved(); back() } catch (e) { setError(e instanceof Error ? e.message : 'No se pudo guardar.') }
    finally { gate.current = false; setBusy(false) }
  }
  const cancel = () => { if (window.confirm('¿Descartar los cambios y volver?')) back() }
  return <WorkPage title={condiciones ? 'Forma de pago negociada' : 'Nuevo compromiso de pago'} fallback="/interno/proveedores" editable busy={busy}>
    {!proveedor ? <p role="alert">No se encontró el proveedor.</p> : <><h2 className="font-semibold">{proveedor.nombre}</h2><fieldset disabled={busy} className="min-w-0 rounded-xl border bg-white p-5">
    {condiciones ? <FormaPagoForm onCancel={cancel} onSave={vals => save(() => crearFormaPagoProveedor(id, vals))} /> : <CompromisoForm proveedorId={id} onCancel={cancel} onSave={vals => save(() => addCompromisoProveedor(vals))} />}
    </fieldset>{error && <p role="alert" className="text-red-800">{error}</p>}</>}
  </WorkPage>
}
