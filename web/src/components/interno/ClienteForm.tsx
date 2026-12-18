'use client'

import { useRef, useState } from 'react'
import { WorkActions } from './WorkPage'
import { markWorkSaved } from '@/lib/workNavigation'
import { useData } from '@/contexts/DataContext'
import { condicionIvaLabels } from '@/lib/facturacion'
import { Cliente, Vendedor } from '@/lib/types'

const PROVINCIAS_AR = [
  'CABA',
  'GBA',
  'Buenos Aires',
  'Catamarca',
  'Chaco',
  'Chubut',
  'Córdoba',
  'Corrientes',
  'Entre Ríos',
  'Formosa',
  'Jujuy',
  'La Pampa',
  'La Rioja',
  'Mendoza',
  'Misiones',
  'Neuquén',
  'Río Negro',
  'Salta',
  'San Juan',
  'San Luis',
  'Santa Cruz',
  'Santa Fe',
  'Santiago del Estero',
  'Tierra del Fuego',
  'Tucumán',
]

interface Props {
  initial?: Cliente
  vendedores: Vendedor[]
  onSave: () => void
  onCancel: () => void
  onBusy?: (busy: boolean) => void
}

export default function ClienteForm({ initial, vendedores, onSave, onCancel, onBusy }: Props) {
  const gate = useRef(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const { addCliente, updateCliente } = useData()
  const [alternativas, setAlternativas] = useState((initial?.direccionesAlternativas ?? []).join('\n'))
  const [form, setForm] = useState({
    diasPlazoPago: initial?.diasPlazoPago ?? 15,
    nombre: initial?.nombre ?? '',
    requiereFactura: initial?.requiereFactura ?? false,
    razonSocial: initial?.razonSocial === initial?.nombre ? '' : (initial?.razonSocial ?? ''),
    domicilioFiscal: initial?.domicilioFiscal ?? '',
    condicionIva: initial?.condicionIva ?? 0,
    calle: initial?.calle ?? '',
    altura: initial?.altura ?? '',
    codigoPostal: initial?.codigoPostal ?? '',
    localidad: initial?.localidad ?? '',
    provincia: initial?.provincia ?? 'Buenos Aires',
    telefono1: initial?.telefono1 ?? '',
    telefono2: initial?.telefono2 ?? '',
    email: initial?.email ?? '',
    cuit: initial?.cuit ?? '',
    vendedorId: initial?.vendedorId ?? '',
  })

  function handleChange(e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) {
    setForm(prev => ({ ...prev, [e.target.name]: e.target.value }))
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    if (gate.current) return
    const correos = form.email.split(',').map(email => email.trim().toLowerCase())
    if (new Set(correos).size > 4) {
      setError('Podés guardar hasta 4 direcciones de correo por cliente.')
      return
    }
    gate.current = true; setSaving(true); onBusy?.(true); setError('')
    try {
    const cliente = { ...form, vendedorId: form.vendedorId || undefined, direccionesAlternativas: alternativas.split('\n').map(d => d.trim()).filter(Boolean) }
    if (initial) {
      await updateCliente(initial.id, cliente)
    } else {
      await addCliente(cliente)
    }
    markWorkSaved(); onSave()
    } catch (e) { setError(e instanceof Error ? e.message : 'No se pudo guardar el cliente.') }
    finally { gate.current = false; setSaving(false); onBusy?.(false) }
  }

  const fieldClass = "w-full border border-[oklch(0.88_0.02_240)] rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-[oklch(0.42_0.14_240)]"
  const labelClass = "block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1"

  return (
    <form onSubmit={handleSubmit} className="space-y-6">
      <fieldset disabled={saving} className="space-y-4 rounded-xl border bg-white p-5"><legend className="font-semibold">Datos generales, contacto y domicilio</legend>
      <div>
        <label htmlFor="cliente-nombre" className={labelClass}>Nombre *</label>
        <input id="cliente-nombre" name="nombre" required value={form.nombre} onChange={handleChange} className={fieldClass} placeholder="Nombre del cliente" />
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div>
          <label htmlFor="cliente-calle" className={labelClass}>Calle</label>
          <input id="cliente-calle" name="calle" value={form.calle} onChange={handleChange} className={fieldClass} placeholder="Av. Corrientes" />
        </div>
        <div>
          <label htmlFor="cliente-altura" className={labelClass}>Altura</label>
          <input id="cliente-altura" name="altura" value={form.altura} onChange={handleChange} className={fieldClass} placeholder="1234" />
        </div>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div>
          <label htmlFor="cliente-codigoPostal" className={labelClass}>Código postal</label>
          <input id="cliente-codigoPostal" name="codigoPostal" value={form.codigoPostal} maxLength={20} onChange={handleChange} className={fieldClass} placeholder="B1636" />
        </div>
        <div>
          <label htmlFor="cliente-localidad" className={labelClass}>Localidad</label>
          <input id="cliente-localidad" name="localidad" value={form.localidad} onChange={handleChange} className={fieldClass} placeholder="Olivos" />
        </div>
        <div>
          <label htmlFor="cliente-provincia" className={labelClass}>Provincia</label>
          <select id="cliente-provincia" name="provincia" value={form.provincia} onChange={handleChange} className={fieldClass}>
            <option value="">Seleccionar…</option>
            {PROVINCIAS_AR.map(p => (
              <option key={p} value={p}>{p}</option>
            ))}
          </select>
        </div>
      </div>

      <label className={labelClass}>Direcciones de entrega alternativas
        <textarea className={fieldClass} rows={2} value={alternativas} onChange={e => setAlternativas(e.target.value)}
          placeholder="Una dirección completa por línea, con calle, altura y localidad" />
      </label>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div>
          <label htmlFor="cliente-telefono1" className={labelClass}>Teléfono 1</label>
          <input id="cliente-telefono1" name="telefono1" value={form.telefono1} onChange={handleChange} className={fieldClass} placeholder="011 15-XXXX-XXXX" />
        </div>
        <div>
          <label htmlFor="cliente-telefono2" className={labelClass}>Teléfono 2</label>
          <input id="cliente-telefono2" name="telefono2" value={form.telefono2} onChange={handleChange} className={fieldClass} placeholder="011 15-XXXX-XXXX" />
        </div>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div>
          <label htmlFor="cliente-email" className={labelClass}>Correos electrónicos</label>
          <input id="cliente-email" name="email" type="email" multiple aria-describedby="cliente-email-ayuda" value={form.email} onChange={handleChange} className={fieldClass} placeholder="compras@empresa.com, pagos@empresa.com" />
          <p id="cliente-email-ayuda" className="mt-1 text-xs text-slate-600">Hasta 4 direcciones, separadas por comas. Todas recibirán las facturas automáticas.</p>
        </div>

      </div>

</fieldset><fieldset disabled={saving} className="space-y-4 rounded-xl border bg-white p-5"><legend className="font-semibold">Condiciones comerciales</legend>      <div>
        <label htmlFor="cliente-vendedorId" className={labelClass}>Vendedor asignado</label>
        <select id="cliente-vendedorId" name="vendedorId" value={form.vendedorId} onChange={handleChange} className={fieldClass}>
          <option value="">Sin asignar</option>
          {vendedores.filter(v => v.activo).map(v => (
            <option key={v.id} value={v.id}>{v.nombre}</option>
          ))}
        </select>
      </div>

      <label className={labelClass}>Plazo de pago (días desde la entrega pactada)
        <input required type="number" min="0" max="3650" step="1" value={form.diasPlazoPago} onChange={e => setForm(p => ({ ...p, diasPlazoPago: Number(e.target.value) }))} className={fieldClass} />
      </label>
</fieldset><fieldset disabled={saving}>      <fieldset className="grid gap-4 rounded-xl border bg-white p-5 sm:grid-cols-2">
        <legend className="font-semibold text-sm">Facturación</legend>
        <label className={labelClass}>¿Requiere factura?
          <select className={fieldClass} value={String(form.requiereFactura)} onChange={e => setForm(p => ({ ...p, requiereFactura: e.target.value === 'true' }))}><option value="false">No</option><option value="true">Sí</option></select>
        </label>
        <label className={labelClass}>Razón social<input className={fieldClass} name="razonSocial" placeholder={form.nombre || 'Nombre del cliente'} value={form.razonSocial} maxLength={200} onChange={handleChange} /></label>
        <label className={labelClass}>Domicilio fiscal<input className={fieldClass} name="domicilioFiscal" value={form.domicilioFiscal} maxLength={300} onChange={handleChange} /></label>
        <label className={labelClass}>Condición frente al IVA<select className={fieldClass} value={form.condicionIva} onChange={e => setForm(p => ({ ...p, condicionIva: Number(e.target.value) }))}>
          <option value={0}>Sin configurar</option>{Object.entries(condicionIvaLabels).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
        </select></label>
        <div>
          <label htmlFor="cliente-cuit" className={labelClass}>CUIT</label>
          <input id="cliente-cuit" name="cuit" value={form.cuit} onChange={handleChange} className={fieldClass} placeholder="20-12345678-9" />
        </div>      </fieldset>
</fieldset>
      {error && <p role="alert" className="rounded-lg bg-red-50 p-4 text-red-800">{error}</p>}
      <WorkActions>
        <button
          type="button"
          disabled={saving} onClick={() => { if (window.confirm('¿Descartar los cambios y volver?')) onCancel() }}
          className="flex-1 border border-[oklch(0.88_0.02_240)] text-[oklch(0.4_0.04_240)] py-2.5 rounded-lg text-sm font-medium hover:bg-[oklch(0.96_0.01_240)] transition-colors"
        >
          Cancelar
        </button>
        <button
          type="submit" disabled={saving}
          className="flex-1 bg-[oklch(0.42_0.14_240)] hover:bg-[oklch(0.52_0.14_240)] text-white py-2.5 rounded-lg text-sm font-semibold transition-colors"
        >
          {saving ? 'Guardando…' : initial ? 'Guardar cambios' : 'Crear cliente'}
        </button>
      </WorkActions>
    </form>
  )
}
