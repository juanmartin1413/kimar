'use client'
import { cn } from '@/lib/utils'
import { useState } from 'react'
import { WorkActions } from './WorkPage'
import { CompromisoProveedor, CreateFormaPagoPayload, CuotaProveedor, MetodoPagoProveedor } from '@/lib/types'
import { generateId } from '@/lib/storage'
import { today, formatPeso } from '@/lib/format'
// --- Compromiso Form ---
export function CompromisoForm({ proveedorId, onSave, onCancel }: {
  proveedorId: string
  onSave: (vals: Omit<CompromisoProveedor, 'id' | 'fechaCreacion'>) => Promise<void>
  onCancel: () => void
}) {
  const [concepto, setConcepto] = useState('')
  const [observaciones, setObservaciones] = useState('')
  const [cuotas, setCuotas] = useState<{ id: string; fecha: string; monto: string; formaPago: MetodoPagoProveedor }[]>([
    { id: generateId(), fecha: today(), monto: '', formaPago: 'transferencia' }
  ])

  function addCuota() {
    setCuotas(prev => [...prev, { id: generateId(), fecha: today(), monto: '', formaPago: 'transferencia' }])
  }

  function updateCuota(id: string, changes: Partial<typeof cuotas[0]>) {
    setCuotas(prev => prev.map(c => c.id === id ? { ...c, ...changes } : c))
  }

  function removeCuota(id: string) {
    setCuotas(prev => prev.filter(c => c.id !== id))
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    const cuotasFinales: CuotaProveedor[] = cuotas.map(c => ({
      id: c.id,
      fecha: c.fecha,
      monto: parseFloat(c.monto) || 0,
      formaPago: c.formaPago,
      estado: 'pendiente',
    }))
    await onSave({ proveedorId, concepto, cuotas: cuotasFinales, observaciones: observaciones || undefined })
  }

  const fieldClass = "w-full border border-[oklch(0.88_0.02_240)] rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-[oklch(0.42_0.14_240)]"
  const totalComp = cuotas.reduce((s, c) => s + (parseFloat(c.monto) || 0), 0)

  return (
    <form onSubmit={handleSubmit} className="space-y-4">
      <div>
        <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Concepto *</label>
        <input value={concepto} onChange={e => setConcepto(e.target.value)} required className={fieldClass} placeholder="Ej: Compra mercadería junio" />
      </div>
      <div>
        <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Observaciones</label>
        <input value={observaciones} onChange={e => setObservaciones(e.target.value)} className={fieldClass} placeholder="Opcional" />
      </div>

      {/* Cuotas */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <p className="text-xs font-medium text-[oklch(0.35_0.06_240)]">Cuotas ({cuotas.length}) — Total: {formatPeso(totalComp)}</p>
          <button type="button" data-work-change onClick={addCuota} className="text-xs text-[oklch(0.42_0.14_240)] hover:underline font-medium">+ Agregar cuota</button>
        </div>
        {cuotas.map(c => (
          <div key={c.id} className="grid grid-cols-1 sm:grid-cols-4 gap-2 items-end">
            <div>
              <label className="block text-xs text-[oklch(0.5_0.04_240)] mb-0.5">Fecha</label>
              <input type="date" value={c.fecha} onChange={e => updateCuota(c.id, { fecha: e.target.value })} className={fieldClass} />
            </div>
            <div>
              <label className="block text-xs text-[oklch(0.5_0.04_240)] mb-0.5">Monto</label>
              <input type="number" value={c.monto} onChange={e => updateCuota(c.id, { monto: e.target.value })} min="0" className={fieldClass} placeholder="0" />
            </div>
            <div>
              <label className="block text-xs text-[oklch(0.5_0.04_240)] mb-0.5">Forma</label>
              <select value={c.formaPago} onChange={e => updateCuota(c.id, { formaPago: e.target.value as MetodoPagoProveedor })} className={fieldClass}>
                <option value="efectivo">Efectivo</option>
                <option value="transferencia">Transferencia</option>
                <option value="echeq">Echeq</option>
              </select>
            </div>
            <button type="button" data-work-change onClick={() => removeCuota(c.id)} className="text-xs text-red-400 hover:text-red-600 py-2">Quitar</button>
          </div>
        ))}
      </div>

      <WorkActions>
        <button type="button" onClick={onCancel} className="flex-1 border border-[oklch(0.88_0.02_240)] text-[oklch(0.4_0.04_240)] py-2.5 rounded-lg text-sm font-medium hover:bg-[oklch(0.96_0.01_240)]">Cancelar</button>
        <button type="submit" disabled={!concepto || cuotas.length === 0} className="flex-1 bg-[oklch(0.42_0.14_240)] hover:bg-[oklch(0.52_0.14_240)] disabled:opacity-50 text-white py-2.5 rounded-lg text-sm font-semibold">Crear compromiso</button>
      </WorkActions>
    </form>
  )
}

// --- Forma de Pago Form ---
export function FormaPagoForm({ onSave, onCancel }: {
  onSave: (vals: CreateFormaPagoPayload) => void | Promise<void>
  onCancel: () => void
}) {
  const [fechaDesde, setFechaDesde] = useState(today())
  const [observaciones, setObservaciones] = useState('')
  const [tramos, setTramos] = useState<{ id: string; porcentaje: string; diasPlazo: string; metodoPago: MetodoPagoProveedor }[]>([
    { id: generateId(), porcentaje: '100', diasPlazo: '0', metodoPago: 'transferencia' }
  ])
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)

  function addTramo() {
    setTramos(prev => [...prev, { id: generateId(), porcentaje: '', diasPlazo: '0', metodoPago: 'transferencia' }])
  }

  function updateTramo(id: string, changes: Partial<typeof tramos[0]>) {
    setTramos(prev => prev.map(t => t.id === id ? { ...t, ...changes } : t))
  }

  function removeTramo(id: string) {
    setTramos(prev => prev.filter(t => t.id !== id))
  }

  const sumaPorcentajes = tramos.reduce((s, t) => s + (parseFloat(t.porcentaje) || 0), 0)

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    if (sumaPorcentajes !== 100) {
      setError(`La suma de los porcentajes debe ser 100 (actual: ${sumaPorcentajes})`)
      return
    }
    setError('')
    setSaving(true)
    try {
      await onSave({
        fechaDesde,
        observaciones: observaciones || undefined,
        tramos: tramos.map((t, i) => ({
          orden: i + 1,
          porcentaje: parseFloat(t.porcentaje) || 0,
          diasPlazo: parseInt(t.diasPlazo, 10) || 0,
          metodoPago: t.metodoPago,
        })),
      })
    } finally {
      setSaving(false)
    }
  }

  const fieldClass = "w-full border border-[oklch(0.88_0.02_240)] rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-[oklch(0.42_0.14_240)]"

  return (
    <form onSubmit={handleSubmit} className="space-y-4">
      <p className="text-xs text-[oklch(0.5_0.04_240)]">
        Los días de cada tramo corren desde la fecha de recepción de la mercadería. Al crearla, la condición anterior (si existe) queda en el historial.
      </p>
      <div>
        <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Vigente desde *</label>
        <input type="date" value={fechaDesde} onChange={e => setFechaDesde(e.target.value)} required className={fieldClass} />
      </div>
      <div>
        <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Observaciones</label>
        <input value={observaciones} onChange={e => setObservaciones(e.target.value)} className={fieldClass} placeholder="Opcional" />
      </div>

      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <p className={cn('text-xs font-medium', sumaPorcentajes === 100 ? 'text-[oklch(0.35_0.06_240)]' : 'text-red-500')}>
            Tramos ({tramos.length}) — Suma: {sumaPorcentajes}%
          </p>
          <button type="button" data-work-change onClick={addTramo} className="text-xs text-[oklch(0.42_0.14_240)] hover:underline font-medium">+ Agregar tramo</button>
        </div>
        {tramos.map(t => (
          <div key={t.id} className="grid grid-cols-12 gap-2 items-end">
            <div className="col-span-6 sm:col-span-3">
              <label className="block text-xs text-[oklch(0.5_0.04_240)] mb-0.5">% del total</label>
              <input type="number" value={t.porcentaje} onChange={e => updateTramo(t.id, { porcentaje: e.target.value })} min="0" max="100" className={fieldClass} placeholder="0" />
            </div>
            <div className="col-span-6 sm:col-span-3">
              <label className="block text-xs text-[oklch(0.5_0.04_240)] mb-0.5">Días de plazo</label>
              <input type="number" value={t.diasPlazo} onChange={e => updateTramo(t.id, { diasPlazo: e.target.value })} min="0" className={fieldClass} placeholder="0" />
            </div>
            <div className="col-span-8 sm:col-span-4">
              <label className="block text-xs text-[oklch(0.5_0.04_240)] mb-0.5">Método</label>
              <select value={t.metodoPago} onChange={e => updateTramo(t.id, { metodoPago: e.target.value as MetodoPagoProveedor })} className={fieldClass}>
                <option value="efectivo">Efectivo</option>
                <option value="transferencia">Transferencia</option>
                <option value="echeq">Echeq</option>
              </select>
            </div>
            <button type="button" data-work-change onClick={() => removeTramo(t.id)} className="col-span-4 sm:col-span-2 text-xs text-red-400 hover:text-red-600 py-2">Quitar</button>
          </div>
        ))}
      </div>

      {error && <p className="text-xs text-red-500">{error}</p>}

      <WorkActions>
        <button type="button" onClick={onCancel} className="flex-1 border border-[oklch(0.88_0.02_240)] text-[oklch(0.4_0.04_240)] py-2.5 rounded-lg text-sm font-medium hover:bg-[oklch(0.96_0.01_240)]">Cancelar</button>
        <button type="submit" disabled={saving || tramos.length === 0} className="flex-1 bg-[oklch(0.42_0.14_240)] hover:bg-[oklch(0.52_0.14_240)] disabled:opacity-50 text-white py-2.5 rounded-lg text-sm font-semibold">
          {saving ? 'Guardando...' : 'Guardar'}
        </button>
      </WorkActions>
    </form>
  )
}
