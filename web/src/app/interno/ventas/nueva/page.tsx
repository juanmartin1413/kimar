'use client'

import { useState, useEffect, useRef } from 'react'
import { useRouter, useSearchParams } from 'next/navigation'
import { useAuth } from '@/contexts/AuthContext'
import { useData } from '@/contexts/DataContext'
import { ItemVenta, Venta } from '@/lib/types'
import { formatPeso, formatFecha, today, addDaysIso } from '@/lib/format'
import { generateId } from '@/lib/storage'
import { Trash2, ArrowLeft, Loader2 } from 'lucide-react'
import Link from 'next/link'
import { EstadoCuentaCliente } from '@/components/interno/EstadoCuentaCliente'
import { DireccionEntrega } from '@/components/interno/DireccionEntrega'
import { EntregaPactada } from '@/components/interno/EntregaPactada'

import { cn } from '@/lib/utils'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { FacturaEditor, FacturaResumen } from '@/components/interno/FacturaEditor'
import { ComprobanteFiscal, DatosFactura, datosFacturaCliente, solicitudFactura, validarDatosFactura, roundMoney } from '@/lib/facturacion'
import { api } from '@/lib/api'
import { esperarFactura } from '@/lib/esperarFactura'


export default function NuevaVentaPage() {
  const { isEncargado, canVerStock, usuario } = useAuth()
  const { data, addVenta, getStockActual, getStockTotal, getCalidadesDelProducto } = useData()
  const router = useRouter()
  const searchParams = useSearchParams()

  const [direccionEntrega, setDireccionEntrega] = useState('')
  const [clienteId, setClienteId] = useState('')
  const [vendedorElegido, setVendedorElegido] = useState<string | null>(null)
  const [pedidoId, setPedidoId] = useState('')
  const [fechaEntrega, setFechaEntrega] = useState(today())
  const [horaEntregaDesde, setDesde] = useState('')
  const [horaEntregaHasta, setHasta] = useState('')
  const [emitirFactura, setEmitirFactura] = useState(false)
  const [preview, setPreview] = useState<ComprobanteFiscal | null>(null)
  const [datosFacturaEditados, setDatosFacturaEditados] = useState<{ clienteId: string; datos: DatosFactura } | null>(null)
  const [reviewedInput, setReviewedInput] = useState('')
  const [preparingPreview, setPreparingPreview] = useState(false)
  const preparingRef = useRef(false)
  const previewGeneration = useRef(0)
  const [saving, setSaving] = useState(false)
  const [generatingInvoice, setGeneratingInvoice] = useState(false)
  const savingRef = useRef(false)
  const waitController = useRef<AbortController | null>(null)
  useEffect(() => () => { waitController.current?.abort(); previewGeneration.current++ }, [])
  const [error, setError] = useState('')
  const [operacionId] = useState(() => crypto.randomUUID())
  const [observaciones, setObservaciones] = useState('')
  const [items, setItems] = useState<ItemVenta[]>([])
  const [productoId, setProductoId] = useState('')
  const [cantidad, setCantidad] = useState('')
  const [precio, setPrecio] = useState('')
  const [calidadId, setCalidadId] = useState('')
  const [confirmSale, setConfirmSale] = useState(false)
  const [showWarning, setShowWarning] = useState(false)
  useEffect(() => { if (showWarning) document.getElementById('revision-factura')?.scrollIntoView({ behavior: 'smooth', block: 'start' }) }, [showWarning])

  useEffect(() => {
    const id = searchParams.get("copiar")
    if (!id) return
    const abort = new AbortController()
    api.get<Venta>("/api/ventas/" + id, abort.signal).then(v => {
      if (abort.signal.aborted) return
      setClienteId(v.clienteId); setVendedorElegido(v.vendedorId); setEmitirFactura(!!v.emitirFactura)
      setDireccionEntrega(v.direccionEntrega ?? "")
      setItems(v.items.map(i => ({ ...i, id: generateId() })))
    }).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [searchParams])

  // Auto-select pedido from URL query param
  useEffect(() => {
    const pid = searchParams.get('pedidoId')
    if (pid && !pedidoId && data.pedidos.some(p => p.id === pid)) {
      onPedidoSelect(pid)
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchParams, data.pedidos])

  const neto = roundMoney(items.reduce((s, i) => s + roundMoney(i.cantidad * i.precioUnitario), 0))
  const iva = emitirFactura ? roundMoney(neto * 0.21) : 0
  const total = roundMoney(neto + iva)
  const destinoPedido = data.pedidos.find(p => p.id === pedidoId)?.direccionEntrega
  const pendingPedidos = data.pedidos.filter(p => p.estado === 'pendiente')
  const selectedProduct = data.productos.find(p => p.id === productoId)
  const unidadLabel = selectedProduct?.unidad === 'unidad' ? 'Unidades' : 'Kg'
  const selectedCliente = data.clientes.find(c => c.id === clienteId)
  const datosFactura = selectedCliente
    ? datosFacturaEditados?.clienteId === clienteId ? datosFacturaEditados.datos : datosFacturaCliente(selectedCliente)
    : null
  const facturaInput = emitirFactura && datosFactura ? JSON.stringify(solicitudFactura(clienteId, items, datosFactura)) : ''
  useEffect(() => { setPreview(null); setReviewedInput(''); previewGeneration.current++ }, [facturaInput])
  const previewActual = !!preview && reviewedInput === facturaInput
  const vendedores = data.vendedores.filter(v => v.habilitadoParaVenta)
  const vendedorPedido = data.pedidos.find(p => p.id === pedidoId)?.vendedorId
  const vendedorAsignado = vendedores.find(v => v.id === vendedorPedido)
    ?? vendedores.find(v => v.id === selectedCliente?.vendedorId)
  const vendedorPorDefecto = isEncargado
    ? vendedores.find(v => v.usuarioId === usuario?.id)
    : (vendedorPedido || selectedCliente?.vendedorId ? undefined : vendedores[0])
  const selectedVendedor = vendedorElegido === null
    ? vendedorAsignado ?? vendedorPorDefecto
    : vendedores.find(v => v.id === vendedorElegido)
  const vendedorId = selectedVendedor?.id ?? ''
  const calidadesActivas = selectedProduct ? getCalidadesDelProducto(selectedProduct.id).filter(c => c.activo) : []
  const requiereCalidad = calidadesActivas.length > 1
  const stockActual = selectedProduct
    ? (calidadId ? getStockActual(selectedProduct.id, calidadId) : getStockTotal(selectedProduct.id))
    : 0
  const cantidadNum = cantidad ? parseFloat(cantidad) : 0
  const stockInsuficiente = cantidadNum > stockActual && stockActual > 0

  // Ítems importados de un pedido cuyo producto exige elegir calidad y todavía no la tienen:
  // no se pueden guardar así, hay que quitarlos y volver a agregarlos eligiendo la calidad.
  const itemsPendientesCalidad = items.filter(it => {
    if (it.calidadId) return false
    const activasProd = getCalidadesDelProducto(it.productoId).filter(c => c.activo)
    return activasProd.length > 1
  })

  // Autoselección silenciosa cuando el producto elegido tiene exactamente 1 calidad activa
  useEffect(() => {
    if (calidadesActivas.length === 1) setCalidadId(calidadesActivas[0].id)
    else setCalidadId('')
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [productoId])

  function onClienteChange(id: string) {
    setDireccionEntrega('')
    setClienteId(id)
    setDatosFacturaEditados(null)
    const cliente = data.clientes.find(c => c.id === id)
    setEmitirFactura(cliente?.requiereFactura ?? false)
    if (cliente?.vendedorId || isEncargado) setVendedorElegido(null)
  }

  function onPedidoSelect(pid: string) {
    setDireccionEntrega('')
    setPedidoId(pid)
    const p = data.pedidos.find(x => x.id === pid)
    if (!p) return
    onClienteChange(p.clienteId)
    setVendedorElegido(null)
    setFechaEntrega(p.fechaEntrega)
    setDesde(p.horaEntregaDesde ?? ''); setHasta(p.horaEntregaHasta ?? '')
    setItems(p.items.map(i => ({ ...i, descripcion: i.productoNombre })))
  }

  function onProductoChange(id: string) {
    setProductoId(id)
    const prod = data.productos.find(p => p.id === id)
    if (prod) setPrecio(String(prod.precioKg))
  }

  function addItem() {
    const prod = data.productos.find(p => p.id === productoId)
    if (!prod || !cantidad || !precio) return
    if (requiereCalidad && !calidadId) return
    const qty = parseFloat(cantidad)
    const pr = parseFloat(precio)
    const calidad = calidadesActivas.find(c => c.id === calidadId)
    setItems(prev => [...prev, {
      id: generateId(),
      productoId: prod.id,
      calidadId: calidadId || undefined,
      calidadNombre: calidad?.nombre,
      descripcion: prod.nombre,
      cantidad: qty,
      precioUnitario: pr,
      subtotal: roundMoney(qty * pr),
    }])
    setProductoId('')
    setCantidad('')
    setPrecio('')
    setCalidadId('')
  }

  function setItemCalidad(itemId: string, calidadIdElegida: string) {
    setItems(prev => prev.map(it => {
      if (it.id !== itemId) return it
      const calidad = getCalidadesDelProducto(it.productoId).find(c => c.id === calidadIdElegida)
      return { ...it, calidadId: calidadIdElegida || undefined, calidadNombre: calidad?.nombre }
    }))
  }

  async function doSave() {
    if (savingRef.current || !vendedorId) return
    if (emitirFactura && !previewActual) { setError('Los datos cambiaron. Volvé y registrá la venta para revisar la factura actualizada.'); return }
    savingRef.current = true
    const controller = new AbortController()
    waitController.current = controller
    setSaving(true); setError('')
    try {

    const result = await addVenta(
      {
        clienteId,
        direccionEntrega: destinoPedido || direccionEntrega || undefined,
        vendedorId,
        pedidoId: pedidoId || undefined,
        fechaEntrega, horaEntregaDesde, horaEntregaHasta,
        emitirFactura, borradorFiscalId: emitirFactura ? preview?.id : undefined, operacionId,
        items,
        total,
        observaciones: observaciones || undefined,
      }
    )

    if (controller.signal.aborted) return
    let resultado = 'sin_factura'
    if (emitirFactura) {
      setGeneratingInvoice(true)
      resultado = await esperarFactura(signal =>
        api.get<{ estado: string }>(`/api/ventas/${result.id}/factura/estado-alta`, signal), controller.signal)
    }
    if (controller.signal.aborted) return
    router.replace(`/interno/ventas?registro=${resultado}&venta=${encodeURIComponent(result.id)}`)
    // Keep the dialog locked until navigation completes, including after the sale is saved.
    } catch (e) {
      if (controller.signal.aborted) return
      setError(e instanceof Error ? e.message : 'No se pudo registrar la venta')
      setSaving(false); setGeneratingInvoice(false); savingRef.current = false
    }
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    if (preparingRef.current || savingRef.current) return
    if (!clienteId || items.length === 0) return
    if (itemsPendientesCalidad.length > 0) return

    if (horaEntregaHasta && horaEntregaHasta <= horaEntregaDesde) { setError('Revisá el horario de entrega.'); return }
    setError('')
    if (!emitirFactura) { setShowWarning(true); return }
    if (!datosFactura) { setError('Seleccioná un cliente para completar los datos de facturación.'); return }
    const validationError = validarDatosFactura(items, datosFactura)
    if (validationError) { setError(validationError); return }
    preparingRef.current = true
    setPreparingPreview(true); setPreview(null); setReviewedInput('')
    const generation = ++previewGeneration.current
    try {
      // El servidor valida los datos y prepara el borrador; todavía no registra la venta ni emite ante ARCA.
      const result = await api.post<ComprobanteFiscal>('/api/ventas/factura/preview', JSON.parse(facturaInput))
      if (generation !== previewGeneration.current) return
      setPreview(result); setReviewedInput(facturaInput); setShowWarning(true)
    } catch (e) {
      if (generation === previewGeneration.current) setError(e instanceof Error ? e.message : 'No se pudo preparar la factura. Revisá los datos y volvé a intentar.')
    } finally {
      preparingRef.current = false
      setPreparingPreview(false)
    }
  }

  const fieldClass = "w-full border border-[oklch(0.88_0.02_240)] rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-[oklch(0.42_0.14_240)]"

  return (
    <div className="max-w-2xl space-y-6">
      <div className="flex items-center gap-3">
        <Link href="/interno/ventas" className="text-[oklch(0.5_0.04_240)] hover:text-[oklch(0.42_0.14_240)] transition-colors">
          <ArrowLeft className="w-5 h-5" />
        </Link>
        <div>
          <h1 className="text-2xl font-bold text-[oklch(0.2_0.06_240)]">Registrar venta</h1>
          <p className="text-sm text-[oklch(0.5_0.04_240)]">Completá los datos de la venta</p>
        </div>
      </div>

      {searchParams.get("copiar") && <p className="rounded-lg bg-amber-50 p-3">Copia de venta. Revisá precios, stock, dirección y fecha antes de registrar.</p>}
      <form onSubmit={handleSubmit} className="space-y-5">
        <fieldset disabled={preparingPreview || saving} className="space-y-5">
        {/* Pedido base */}
        {pendingPedidos.length > 0 && (
          <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm p-6">
            <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Basarse en un pedido (opcional)</label>
            <select value={pedidoId} onChange={e => onPedidoSelect(e.target.value)} className={fieldClass}>
              <option value="">Sin pedido de origen</option>
              {pendingPedidos.map(p => {
                const cl = data.clientes.find(c => c.id === p.clienteId)
                return <option key={p.id} value={p.id}>{cl?.nombre} — {formatFecha(p.fecha)}</option>
              })}
            </select>
          </div>
        )}

        {/* Datos principales */}
        <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm p-6 space-y-4">
          <h2 className="font-semibold text-[oklch(0.25_0.06_240)]">Datos de la venta</h2>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Cliente *</label>
              <select disabled={!!pedidoId} value={clienteId} onChange={e => onClienteChange(e.target.value)} required className={fieldClass}>
                <option value="">Seleccionar…</option>
                {data.clientes.filter(c => c.activo).map(c => (
                  <option key={c.id} value={c.id}>{c.nombre}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Vendedor *</label>
              <select required disabled={isEncargado} value={vendedorId} onChange={e => setVendedorElegido(e.target.value)} className={fieldClass}>
                <option value="">Seleccionar...</option>
                {vendedores.map(v => (
                  <option key={v.id} value={v.id}>{v.nombre}</option>
                ))}
              </select>
            </div>
          </div>

        <EstadoCuentaCliente clienteId={clienteId} />
        {destinoPedido
          ? <p>Dirección de entrega: {destinoPedido}</p>
          : <DireccionEntrega cliente={selectedCliente} valor={direccionEntrega} onChange={setDireccionEntrega} />}
        <EntregaPactada fecha={fechaEntrega} desde={horaEntregaDesde} hasta={horaEntregaHasta} onChange={(f,d,h) => { setFechaEntrega(f); setDesde(d); setHasta(h) }} />
          {(selectedCliente || selectedVendedor) && (
            <div className="bg-[oklch(0.96_0.02_240)] rounded-lg px-4 py-2.5 text-sm text-[oklch(0.35_0.08_240)]">
              {selectedCliente && <span className="font-medium">{selectedCliente.nombre}</span>}
              {selectedCliente && selectedVendedor && <span className="text-[oklch(0.55_0.04_240)]"> · </span>}
              {selectedVendedor && <span>Vendedor: <span className="font-medium">{selectedVendedor.nombre}</span></span>}
            </div>
          )}

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Emitir factura</label>
              <select value={String(emitirFactura)} onChange={e => setEmitirFactura(e.target.value === 'true')} className={fieldClass}><option value="false">No</option><option value="true">Sí</option></select>
            </div>
          </div>
          <p className="text-xs text-[oklch(0.55_0.04_240)] -mt-2">
            El N° de remito se asigna automáticamente al guardar la venta.
          </p>
        </div>

        {/* Productos */}
        <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm p-6 space-y-4">
          <h2 className="font-semibold text-[oklch(0.25_0.06_240)]">Productos</h2>

          <div className="border border-dashed border-[oklch(0.85_0.03_240)] rounded-lg p-4 space-y-3">
            <p className="text-xs font-medium text-[oklch(0.45_0.04_240)]">Agregar producto</p>
            <div className="grid grid-cols-3 gap-2">
              <select value={productoId} onChange={e => onProductoChange(e.target.value)} className={fieldClass}>
                <option value="">Producto…</option>
                {data.productos.filter(p => p.activo).map(p => (
                  <option key={p.id} value={p.id}>{p.nombre}</option>
                ))}
              </select>
              <input
                type="number"
                value={cantidad}
                onChange={e => setCantidad(e.target.value)}
                placeholder={unidadLabel}
                min="0"
                step="0.5"
                className={fieldClass}
              />
              <input
                type="number"
                value={precio}
                onChange={e => setPrecio(e.target.value)}
                placeholder="$/unidad"
                min="0"
                className={fieldClass}
              />
            </div>
            {requiereCalidad && (
              <select value={calidadId} onChange={e => setCalidadId(e.target.value)} required className={fieldClass}>
                <option value="">Calidad… (uso interno)</option>
                {calidadesActivas.map(c => (
                  <option key={c.id} value={c.id}>{c.nombre}</option>
                ))}
              </select>
            )}
            {selectedProduct && canVerStock && (
              <div className={`text-xs px-3 py-2 rounded ${stockActual < 0 ? 'bg-amber-100 text-amber-900' : stockActual === 0 ? 'bg-red-100 text-red-800' : stockInsuficiente ? 'bg-orange-100 text-orange-800' : 'bg-green-100 text-green-800'}`}>
                <span className="font-semibold">Stock {calidadId ? 'de esta calidad' : 'actual'}: {stockActual.toFixed(2)} {unidadLabel.toLowerCase()}</span>
                {stockActual < 0 && <span> — ⚠ Stock negativo</span>}
                {stockActual === 0 && <span> — ⚠️ SIN STOCK DISPONIBLE</span>}
                {stockInsuficiente && <span> — ⚠️ Stock insuficiente: solicitadas {cantidadNum.toFixed(2)}, disponibles {stockActual.toFixed(2)}</span>}
              </div>
            )}
            <button
              type="button"
              onClick={addItem}
              disabled={!productoId || !cantidad || !precio || (requiereCalidad && !calidadId)}
              className="text-sm bg-[oklch(0.92_0.04_240)] hover:bg-[oklch(0.85_0.05_240)] disabled:opacity-50 text-[oklch(0.35_0.10_240)] px-4 py-1.5 rounded-lg font-medium transition-colors"
            >
              + Agregar
            </button>
          </div>

          {items.length > 0 ? (
            <div className="space-y-1.5">
              {items.map((item, idx) => {
                const pendienteCalidad = itemsPendientesCalidad.some(p => p.id === item.id)
                return (
                  <div
                    key={item.id}
                    className={cn(
                      'flex items-center justify-between rounded-lg px-4 py-2 text-sm',
                      pendienteCalidad ? 'bg-orange-100' : 'bg-[oklch(0.97_0.01_240)]'
                    )}
                  >
                    <span className="flex-1">
                      {item.cantidad} × {item.descripcion}{item.calidadNombre ? ` (${item.calidadNombre})` : ''}
                      {pendienteCalidad && (
                        <div className="flex items-center gap-2 mt-1">
                          <span className="text-xs text-orange-700 font-medium whitespace-nowrap">⚠️ Elegí la calidad:</span>
                          <select
                            value=""
                            onChange={e => setItemCalidad(item.id, e.target.value)}
                            className="text-xs border border-orange-300 rounded px-2 py-1 bg-white"
                          >
                            <option value="">Calidad…</option>
                            {getCalidadesDelProducto(item.productoId).filter(c => c.activo).map(c => (
                              <option key={c.id} value={c.id}>{c.nombre}</option>
                            ))}
                          </select>
                        </div>
                      )}
                    </span>
                    <div className="flex items-center gap-3">
                      <span className="font-semibold tabular-nums">{formatPeso(item.subtotal)}</span>
                      <button type="button" onClick={() => setItems(p => p.filter((_, i) => i !== idx))}>
                        <Trash2 className="w-3.5 h-3.5 text-red-400 hover:text-red-600" />
                      </button>
                    </div>
                  </div>
                )
              })}
              <div className="text-right font-bold text-[oklch(0.25_0.06_240)] pr-4 pt-1">
                Total: {formatPeso(total)}
              </div>
            </div>
          ) : (
            <p className="text-center py-4 text-sm text-[oklch(0.55_0.04_240)]">Agregá al menos un producto</p>
          )}
        </div>

        {emitirFactura && datosFactura && <FacturaEditor items={items} value={datosFactura} onChange={datos => setDatosFacturaEditados({ clienteId, datos })} />}
        <p className="text-sm font-semibold">Neto: {formatPeso(neto)}{emitirFactura && <> · IVA 21%: {formatPeso(iva)}</>} · Total a cobrar: {formatPeso(total)}</p>
        <div className="rounded-xl border bg-white p-5 space-y-3">
          <h2 className="font-semibold">Condición de pago</h2>
          <p>{selectedCliente?.diasPlazoPago ?? 15} días desde la entrega pactada. Vencimiento: {fechaEntrega && formatFecha(addDaysIso(fechaEntrega, selectedCliente?.diasPlazoPago ?? 15))}</p>
          <p className="text-sm">Se generará un compromiso por {formatPeso(total)}. El medio de pago se registra al cobrar.</p>
        </div>

        {/* Observaciones */}
        <div className="bg-white rounded-xl border border-[oklch(0.9_0.01_240)] shadow-sm p-6">
          <label className="block text-xs font-medium text-[oklch(0.35_0.06_240)] mb-1">Observaciones</label>
          <textarea
            value={observaciones}
            onChange={e => setObservaciones(e.target.value)}
            rows={3}
            className={fieldClass}
            placeholder="Notas de la venta…"
          />
        </div>

        </fieldset>
        {preparingPreview && <p role="status" aria-live="polite" className="text-blue-800">Validando datos y preparando la factura…</p>}
        {error && <p role="alert" className="text-red-700">{error}</p>}
        {showWarning && !saving && <section id="revision-factura" className="space-y-4 rounded-xl border bg-white p-5">
          <h2 className="text-xl font-semibold">Revisar y confirmar venta</h2>
          {emitirFactura && preview ? <FacturaResumen comprobante={preview} /> : <p>Se registrará la venta sin factura, con remito.</p>}
          <div className="sticky bottom-0 flex flex-wrap justify-end gap-3 border-t bg-white p-4">
            <button type="button" onClick={() => setShowWarning(false)} className="rounded-lg border px-4 py-2">Volver y corregir</button>
            <button type="button" disabled={emitirFactura && !previewActual} onClick={() => setConfirmSale(true)} className="rounded-lg bg-blue-700 px-4 py-2 text-white disabled:opacity-50">Continuar a confirmación</button>
          </div>
        </section>}
        <Dialog open={confirmSale} onOpenChange={open => { if (!saving) setConfirmSale(open) }}>
          <DialogContent showCloseButton={!saving} className="max-h-[90vh] overflow-y-auto sm:max-w-2xl">
            {saving ? <div role="status" aria-live="polite" className="flex flex-col items-center gap-4 py-10 text-center">
              <Loader2 aria-hidden="true" className="h-10 w-10 animate-spin text-blue-700" />
              <DialogTitle>{generatingInvoice ? 'Generando factura' : 'Registrando venta'}</DialogTitle>
              <p className="text-sm text-gray-600">{generatingInvoice ? 'Estamos esperando la respuesta de ARCA. Al terminar, volverás al listado de ventas.' : 'Estamos guardando los datos de la venta.'}</p>
              {generatingInvoice && <p className="text-xs text-gray-500">Tu venta ya está registrada. Si la emisión demora, continuará en segundo plano.</p>}
            </div> : <>
            <DialogTitle>Confirmar registro de venta</DialogTitle>
            <p>{selectedCliente?.nombre} · Total a cobrar: <strong>{formatPeso(total)}</strong></p>
            <p className={cn('rounded-lg p-4 text-lg font-bold', emitirFactura ? 'bg-blue-50 text-blue-900' : 'bg-amber-50 text-amber-900')}>
              {emitirFactura ? 'SE EMITIRÁ FACTURA A' : 'NO SE EMITIRÁ FACTURA — SOLO REMITO'}
            </p>
            {!emitirFactura && selectedCliente?.requiereFactura && <p className="text-amber-800">Este cliente tiene configurado que requiere factura. Elegiste No para esta operación.</p>}

            {emitirFactura && <p className="text-sm">Si ARCA no responde, la venta continúa y la emisión se reintenta automáticamente. Podés consultar su estado desde Facturación.</p>}
            {error && <p role="alert" className="text-red-700">{error}</p>}
            <div className="flex gap-3">
              <button type="button" disabled={saving} onClick={() => { setConfirmSale(false); setShowWarning(false) }} className="rounded-lg border px-4 py-2">Volver y corregir</button>
              <button type="button" disabled={saving || (emitirFactura && !previewActual)} onClick={doSave} className="rounded-lg bg-blue-700 text-white px-4 py-2 disabled:opacity-50">{saving ? 'Registrando…' : emitirFactura ? 'Confirmar venta y emitir factura' : 'Confirmar venta sin emitir factura'}</button>
            </div>
            </>}
          </DialogContent>
        </Dialog>

        {!showWarning && (
          <div className="flex gap-3">
            <Link
              href="/interno/ventas"
              className="flex-1 text-center border border-[oklch(0.88_0.02_240)] text-[oklch(0.4_0.04_240)] py-3 rounded-lg text-sm font-medium hover:bg-[oklch(0.96_0.01_240)] transition-colors"
            >
              Cancelar
            </Link>
            <button
              type="submit"
              disabled={saving || preparingPreview || !clienteId || !vendedorId || items.length === 0 || itemsPendientesCalidad.length > 0}
              title={itemsPendientesCalidad.length > 0 ? 'Hay ítems que requieren elegir una calidad' : undefined}
              className="flex-1 bg-[oklch(0.42_0.14_240)] hover:bg-[oklch(0.52_0.14_240)] disabled:opacity-50 text-white py-3 rounded-lg text-sm font-semibold transition-colors"
            >
              {preparingPreview ? 'Preparando factura…' : 'Registrar venta'}
            </button>
          </div>
        )}
      </form>
    </div>
  )
}
