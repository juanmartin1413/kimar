'use client'

import { useRef, useState } from 'react'
import { useData } from '@/contexts/DataContext'
import { WorkPage, WorkActions, useWorkReturn } from './WorkPage'
import { useSearchParams } from 'next/navigation'
import { markWorkSaved } from '@/lib/workNavigation'
import { AdjuntosCompra } from './AdjuntosCompra'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { formatPeso, today } from '@/lib/format'
import { Compra } from '@/lib/types'
import { generateId } from '@/lib/storage'
import { cn } from '@/lib/utils'
import { Trash2 } from 'lucide-react'


interface ItemForm {
  key: string
  productoId: string
  calidadId: string
  cantidad: string
  precioUnitario: string
}

function nuevoItem(): ItemForm {
  return { key: generateId(), productoId: '', calidadId: '', cantidad: '', precioUnitario: '' }
}

export function RegistrarCompraPage() {
  const params = useSearchParams(); const { back } = useWorkReturn('/interno/compras'); const gate = useRef(false)
  const { data, registrarCompra, getCalidadesDelProducto, getFormaPagoVigente } = useData()

  const [proveedorId, setProveedorId] = useState('')
  const [fechaRecepcion, setFechaRecepcion] = useState(today())
  const [nroRemito, setNroRemito] = useState('')
  const [nroFactura, setNroFactura] = useState('')
  const [observaciones, setObservaciones] = useState('')
  const [items, setItems] = useState<ItemForm[]>([nuevoItem()])
  const [uploading, setUploading] = useState(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')

  // Tras crear la compra, se ofrece adjuntar fotos (necesitan el id ya generado)
  const [compraCreada, setCompraCreada] = useState<Compra | null>(null)
  const compraId = params.get('compraId')
  const registrada = compraCreada || data.compras.find(c => c.id === compraId)

  function addItem() {
    setItems(prev => [...prev, nuevoItem()])
  }

  function updateItem(key: string, changes: Partial<ItemForm>) {
    setItems(prev => prev.map(i => i.key === key ? { ...i, ...changes } : i))
  }

  function removeItem(key: string) {
    setItems(prev => prev.filter(i => i.key !== key))
  }

  const formaPagoVigente = proveedorId ? getFormaPagoVigente(proveedorId) : undefined
  const total = items.reduce((s, i) => s + (parseFloat(i.cantidad) || 0) * (parseFloat(i.precioUnitario) || 0), 0)
  const productosItems = data.productos.filter(p => p.activo).map(p => ({ value: p.id, label: p.nombre }))
  const proveedoresItems = data.proveedores.filter(p => p.activo).map(p => ({ value: p.id, label: p.nombre }))

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    if (gate.current) return
    if (!proveedorId || !nroRemito || items.length === 0) return
    if (!formaPagoVigente) {
      setError('Este proveedor no tiene una forma de pago negociada configurada. Configurala desde la pantalla de Proveedores antes de registrar la compra.')
      return
    }
    setError('')
    gate.current = true; setSaving(true)
    try {
      const compra = await registrarCompra({
        proveedorId,
        fechaRecepcion,
        nroRemito,
        nroFactura: nroFactura || undefined,
        observaciones: observaciones || undefined,
        items: items
          .filter(i => i.productoId && parseFloat(i.cantidad) > 0)
          .map(i => ({
            productoId: i.productoId,
            calidadId: i.calidadId || undefined,
            cantidad: parseFloat(i.cantidad) || 0,
            precioUnitario: parseFloat(i.precioUnitario) || 0,
          })),
      })
      setCompraCreada(compra); markWorkSaved()
      const url = new URL(window.location.href); url.searchParams.set('compraId', compra.id); window.history.replaceState(null, '', url.pathname + url.search)
    } catch (err) {
      setError(extraerError(err))
    } finally {
      gate.current = false; setSaving(false)
    }
  }

  return (
    <WorkPage title={registrada ? 'Compra registrada' : 'Registrar compra'} fallback="/interno/compras" editable={!registrada} busy={saving || uploading}>
      {compraId && !registrada ? <p role="alert">No se encontró la compra registrada.</p> : registrada ? <div className="space-y-5 rounded-xl border bg-white p-5">
        <p>Compra {registrada.nroRemito} registrada por {formatPeso(registrada.total)}. Se generó el compromiso de pago.</p>
        <h2 className="font-semibold">Adjuntar comprobantes (opcional)</h2>
        <AdjuntosCompra compraId={registrada.id} onBusy={setUploading} />
        <WorkActions><Button disabled={uploading} onClick={back}>Listo</Button></WorkActions>
      </div>
        : (
          <form onSubmit={handleSubmit} className="space-y-5 rounded-xl border bg-white p-5">
            <fieldset disabled={saving} className="space-y-5 min-w-0"><div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <Label htmlFor="proveedor">Proveedor *</Label>
                <Select value={proveedorId} onValueChange={v => setProveedorId(v ?? '')} items={proveedoresItems}>
                  <SelectTrigger id="proveedor" className="w-full">
                    <SelectValue placeholder="Seleccionar proveedor" />
                  </SelectTrigger>
                  <SelectContent>
                    {proveedoresItems.map(p => (
                      <SelectItem key={p.value} value={p.value} label={p.label}>{p.label}</SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
              <div>
                <Label htmlFor="fechaRecepcion">Fecha de recepción *</Label>
                <Input id="fechaRecepcion" type="date" value={fechaRecepcion} onChange={e => setFechaRecepcion(e.target.value)} />
              </div>
            </div>

            {proveedorId && !formaPagoVigente && (
              <p className="text-xs text-red-500 bg-red-50 border border-red-200 rounded-lg px-3 py-2">
                Este proveedor no tiene una forma de pago negociada configurada. Configurala desde Proveedores antes de continuar.
              </p>
            )}
            {formaPagoVigente && (
              <p className="text-xs text-gray-500">
                Forma de pago vigente: {formaPagoVigente.tramos.map(t => `${t.porcentaje}% a ${t.diasPlazo}d (${t.metodoPago})`).join(' + ')}
              </p>
            )}

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <Label htmlFor="nroRemito">Nro. de remito *</Label>
                <Input id="nroRemito" value={nroRemito} onChange={e => setNroRemito(e.target.value)} placeholder="Ej: 0001-00001234" />
              </div>
              <div>
                <Label htmlFor="nroFactura">Nro. de factura</Label>
                <Input id="nroFactura" value={nroFactura} onChange={e => setNroFactura(e.target.value)} placeholder="Opcional" />
              </div>
            </div>

            {/* Items */}
            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <p className="text-sm font-medium">Ítems ({items.length}) — Total: {formatPeso(total)}</p>
                <Button type="button" variant="outline" size="sm" data-work-change onClick={addItem}>+ Agregar ítem</Button>
              </div>
              {items.map(item => (
                <ItemRow
                  key={item.key}
                  item={item}
                  productosItems={productosItems}
                  calidades={item.productoId ? getCalidadesDelProducto(item.productoId).filter(c => c.activo) : []}
                  onChange={changes => updateItem(item.key, changes)}
                  onRemove={() => removeItem(item.key)}
                />
              ))}
            </div>

            <div>
              <Label htmlFor="observaciones">Observaciones</Label>
              <Textarea id="observaciones" value={observaciones} onChange={e => setObservaciones(e.target.value)} placeholder="Opcional" />
            </div>

            {error && <p className="text-xs text-red-500">{error}</p>}

            </fieldset><WorkActions><strong className="mr-auto">Total: {formatPeso(total)}</strong>
              <Button type="button" variant="outline" disabled={saving} onClick={() => { if (window.confirm('¿Descartar la compra sin guardar?')) back() }}>Cancelar</Button>
              <Button
                type="submit"
                disabled={saving || !proveedorId || !nroRemito || !formaPagoVigente || items.every(i => !i.productoId || !(parseFloat(i.cantidad) > 0))}
              >
                {saving ? 'Guardando...' : 'Registrar compra'}
              </Button>
            </WorkActions>
          </form>
        )}
    </WorkPage>
  )
}

function ItemRow({ item, productosItems, calidades, onChange, onRemove }: {
  item: ItemForm
  productosItems: { value: string; label: string }[]
  calidades: { id: string; nombre: string }[]
  onChange: (changes: Partial<ItemForm>) => void
  onRemove: () => void
}) {
  const requiereCalidad = calidades.length > 1
  const subtotal = (parseFloat(item.cantidad) || 0) * (parseFloat(item.precioUnitario) || 0)

  return (
    <div className="grid grid-cols-12 gap-2 items-end border border-gray-100 rounded-lg p-2">
      <div className={requiereCalidad ? 'col-span-12 md:col-span-4' : 'col-span-12 md:col-span-6'}>
        <Label className="text-xs">Producto</Label>
        <Select value={item.productoId} onValueChange={v => onChange({ productoId: v ?? '', calidadId: '' })} items={productosItems}>
          <SelectTrigger className="w-full">
            <SelectValue placeholder="Producto" />
          </SelectTrigger>
          <SelectContent>
            {productosItems.map(p => (
              <SelectItem key={p.value} value={p.value} label={p.label}>{p.label}</SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      {requiereCalidad && (
        <div className="col-span-12 md:col-span-3">
          <Label className="text-xs">Calidad</Label>
          <Select value={item.calidadId} onValueChange={v => onChange({ calidadId: v ?? '' })} items={calidades.map(c => ({ value: c.id, label: c.nombre }))}>
            <SelectTrigger className="w-full">
              <SelectValue placeholder="Calidad" />
            </SelectTrigger>
            <SelectContent>
              {calidades.map(c => (
                <SelectItem key={c.id} value={c.id} label={c.nombre}>{c.nombre}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
      )}
      <div className="col-span-6 md:col-span-2">
        <Label className="text-xs">Cantidad (kg)</Label>
        <Input type="number" step="0.01" min="0" value={item.cantidad} onChange={e => onChange({ cantidad: e.target.value })} placeholder="0" />
      </div>
      <div className="col-span-6 md:col-span-2">
        <Label className="text-xs">Precio unit.</Label>
        <Input type="number" step="0.01" min="0" value={item.precioUnitario} onChange={e => onChange({ precioUnitario: e.target.value })} placeholder="0" />
      </div>
      <div className={cn('flex items-center justify-end gap-1.5', 'col-span-12 md:col-span-2')}>
        <span className="text-xs text-gray-500 tabular-nums">{formatPeso(subtotal)}</span>
        <button type="button" aria-label="Quitar producto" data-work-change onClick={onRemove} className="text-gray-400 hover:text-red-500">
          <Trash2 className="w-4 h-4" />
        </button>
      </div>
    </div>
  )
}

function extraerError(err: unknown): string {
  if (err instanceof Error) {
    try {
      const parsed = JSON.parse(err.message)
      if (parsed?.error) return String(parsed.error)
    } catch { /* no era JSON */ }
    return err.message
  }
  return 'Ocurrió un error al registrar la compra.'
}
