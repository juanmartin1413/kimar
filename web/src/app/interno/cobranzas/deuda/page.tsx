'use client'

import { Suspense, useRef, useState } from 'react'
import { useRouter, useSearchParams } from 'next/navigation'
import { useData } from '@/contexts/DataContext'
import { api } from '@/lib/api'
import { addDaysIso, formatFecha, formatPesoFiscal as formatPeso, today } from '@/lib/format'
import { Datos, Externa, Factura, externasUrl } from '@/lib/deudas'
import { QueryState, useApiQuery } from '@/components/interno/QueryState'
import { DeudaDetalle } from '@/components/interno/DeudaDetalle'

const field = 'block w-full rounded-lg border bg-white p-2 disabled:bg-slate-100'
const button = 'rounded-lg border px-4 py-2 text-blue-900 disabled:opacity-50'
const nueva = (clienteId: string, dias: number): Datos => ({
  clienteId, fechaOperacion: today(), vencimiento: addDaysIso(today(),dias), total: 0, items: [], historicos: []
})

function Formulario({ original, factura, facturaId, deudas }: {original?: Externa; factura?: Factura; facturaId?: string; deudas: Externa[]}) {
  const { data, refrescarCobros } = useData()
  const router = useRouter()
  const plazo = (id: string) => data.clientes.find(c => c.id === id)?.diasPlazoPago ?? 15
  const cliente = factura?.clienteId ?? ''
  const [d,set] = useState<Datos>(() => original ? {...original.datos, motivo:''} : factura ? {
    ...nueva(cliente,plazo(cliente)), fechaOperacion:factura.fecha, vencimiento:addDaysIso(factura.fecha,plazo(cliente)),
    items:factura.items, total:factura.total
  } : nueva('',15))
  const [vinculo,vincular] = useState('')
  const [ajuste,ajustar] = useState(!!original || !!factura)
  const [error,setError] = useState('')
  const [pendiente,esperar] = useState(false)
  const [mensaje,avisar] = useState('')
  const [busy,lock] = useState(false)
  const [confirmar,confirm] = useState(false)
  const operacion = useRef('')
  const seleccion = deudas.find(x=>x.id===vinculo)
  const suma = d.items.reduce((a,i)=>a+Math.round((i.cantidad*i.precio+Number.EPSILON)*100),0)/100
  const total = ajuste || !d.items.length ? d.total : suma
  const saldo = (Math.round(total*100) - d.historicos.reduce((a,p)=>a+Math.round(p.monto*100),0))/100
  const candidatos = deudas.filter(x=>x.clienteId===d.clienteId && x.origen==='manual' && x.datos.total===total && x.estado!=='cancelado')
  function cambiar(p: Partial<Datos>) {
    set({...d,...p})
    confirm(false)
    setError('')
    avisar('')
  }
  async function guardar(otra: boolean) {
    if(busy) return
    lock(true)
    setError('')
    operacion.current ||= crypto.randomUUID()
    try {
      const edit = seleccion ?? original
      await api.post('/api/cobranzas/deudas',{...d,total,operacionId:operacion.current, facturaId,
        id:edit?.id,revisionId:edit?.revisionId,confirmarCoincidencia:confirmar,
        remito:d.remito?.trim() || null,factura:d.factura?.trim() || null})
      await refrescarCobros().catch(()=>{})
      if(!otra) { router.push('/interno/cobranzas'); return }
      esperar(false)
      set(nueva(d.clienteId,plazo(d.clienteId)))
      ajustar(false)
      confirm(false)
      operacion.current=''
      avisar('Deuda guardada. Podés cargar otra operación.')
    } catch(e) {
      const status = (e as {status?:number}).status
      esperar(!status || status>=500)
      setError(e instanceof Error ? e.message : 'No se pudo guardar.')
    } finally { lock(false) }
  }
  return <form className="mx-auto max-w-4xl space-y-5 rounded-xl border bg-white p-5 text-sm" onSubmit={e=>{
    e.preventDefault()
    guardar((e.nativeEvent as SubmitEvent).submitter?.id==='otra')
  }}>
    <h1 className="text-2xl font-bold">{original?'Corregir deuda':factura?'Generar deuda · FC '+factura.numero:'Nueva deuda'}</h1>
    {factura && <p>{factura.receptorRazonSocial} · Total fiscal {formatPeso(factura.total)}</p>}
    {mensaje && <p role="status" className="text-green-800">{mensaje}</p>}
    <fieldset disabled={busy||pendiente} className="space-y-5">
      <label className="block">Cliente<select className={field} required disabled={!!original || !!factura?.clienteId} value={d.clienteId} onChange={e=>{
        vincular('')
        cambiar({clienteId:e.target.value,vencimiento:addDaysIso(d.fechaOperacion||today(),plazo(e.target.value))})
      }}><option value="">Seleccionar…</option>{data.clientes.filter(c=>c.activo || c.id===d.clienteId).map(c=><option key={c.id} value={c.id}>{c.nombre}</option>)}</select></label>
      {factura && candidatos.length>0 && <label className="block rounded-lg bg-amber-50 p-3">Hay deudas manuales del mismo importe. Para conservar sus pagos, elegí la que corresponde.
        <select className={field} value={vinculo} onChange={e=>vincular(e.target.value)}><option value="">Crear una deuda independiente</option>
          {candidatos.map(c=><option value={c.id} key={c.id}>{formatFecha(c.datos.fechaOperacion)} · Rem. {c.datos.remito || '—'} · Saldo {formatPeso(c.saldo)}</option>)}</select></label>}
      {seleccion ? <DeudaDetalle deuda={seleccion} gestion={false}/> : <>
        <div className="grid gap-3 sm:grid-cols-2">
          <label>Fecha de operación<input className={field} type="date" required max={today()} disabled={!!factura} value={d.fechaOperacion} onChange={e=>cambiar({fechaOperacion:e.target.value,vencimiento:e.target.value?addDaysIso(e.target.value,plazo(d.clienteId)):''})}/></label>
          <label>Vencimiento<input className={field} type="date" required min={d.fechaOperacion} value={d.vencimiento} onChange={e=>cambiar({vencimiento:e.target.value})}/></label>
          <label>Remito externo<input className={field} value={d.remito??''} onChange={e=>cambiar({remito:e.target.value})}/></label>
          {!factura && <><label>Factura externa<input className={field} value={d.factura??''} onChange={e=>cambiar({factura:e.target.value})}/></label>
          <label>Razón social emisora<input className={field} value={d.emisor??''} onChange={e=>cambiar({emisor:e.target.value})}/></label></>}
          <label>Observaciones<textarea className={field} maxLength={500} value={d.observaciones??''} onChange={e=>cambiar({observaciones:e.target.value})}/></label>
        </div>
        <h2 className="font-bold">Detalle del pedido</h2>
        <datalist id="productos">{data.productos.map(p=><option key={p.id} value={p.nombre}/>)}</datalist>
        {d.items.map((i,k)=>{
          const actualizar = (p:Partial<typeof i>)=>cambiar({items:d.items.map((x,j)=>k===j?{...x,...p}:x)})
          return <fieldset key={k} disabled={!!factura} className="grid items-end gap-2 sm:grid-cols-[2fr_1fr_1fr_1fr_auto]">
            <label>Producto<input required list="productos" className={field} value={i.descripcion} onChange={e=>actualizar({descripcion:e.target.value,unidad:data.productos.find(p=>p.nombre===e.target.value)?.unidad??i.unidad})}/></label>
            <label>Unidad<input className={field} value={i.unidad} onChange={e=>actualizar({unidad:e.target.value})}/></label>
            <label>Cantidad<input required type="number" min="0.001" step="any" className={field} value={i.cantidad||''} onChange={e=>actualizar({cantidad:+e.target.value})}/></label>
            <label>Precio unitario<input required type="number" min="0" step="any" className={field} value={i.precio} onChange={e=>actualizar({precio:+e.target.value})}/></label>
            {!factura && <button type="button" className={button} onClick={()=>cambiar({items:d.items.filter((_,j)=>k!==j)})}>Quitar</button>}
          </fieldset>
        })}
        {!factura && <button type="button" className={button} onClick={()=>cambiar({items:[...d.items,{descripcion:'',cantidad:1,precio:0,unidad:'kg'}]})}>+ Producto</button>}
        {!factura && d.items.length>0 && <label className="block"><input type="checkbox" checked={ajuste} onChange={e=>{ajustar(e.target.checked);cambiar({total:suma})}}/> Ajustar total calculado de {formatPeso(suma)}</label>}
        <label className="block">Importe original<input type="number" min="0.01" step="0.01" className={field} required disabled={!!factura||(!ajuste&&!!d.items.length)} value={total||''} onChange={e=>cambiar({total:+e.target.value})}/></label>
        {(original || (!factura && d.items.length>0 && suma!==total)) && <label className="block">Motivo de la corrección<input required className={field} value={d.motivo??''} onChange={e=>cambiar({motivo:e.target.value})}/></label>}
        <section className="space-y-3 rounded-xl bg-slate-50 p-4">
          <h2 className="font-bold">Pagos históricos</h2>
          <p>Reducen el saldo sin registrar ingresos de caja. Para pagos nuevos usá Ingresar cobro.</p>
          {d.historicos.map((p,k)=>{
            const actualizar = (v:Partial<typeof p>)=>cambiar({historicos:d.historicos.map((x,j)=>j===k?{...x,...v}:x)})
            return <div key={k} className="grid items-end gap-2 sm:grid-cols-4">
              <label>Fecha<input className={field} type="date" max={today()} required value={p.fecha} onChange={e=>actualizar({fecha:e.target.value})}/></label>
              <label>Medio<select className={field} value={p.formaPago} onChange={e=>actualizar({formaPago:e.target.value})}>{['efectivo','transferencia','cheque'].map(m=><option key={m}>{m}</option>)}</select></label>
              <label>Importe<input required className={field} type="number" step="0.01" min="0.01" value={p.monto||''} onChange={e=>actualizar({monto:+e.target.value})}/></label>
              <button type="button" className={button} onClick={()=>cambiar({historicos:d.historicos.filter((_,j)=>k!==j)})}>Quitar</button>
            </div>
          })}
          <button type="button" className={button} onClick={()=>cambiar({historicos:[...d.historicos,{fecha:d.fechaOperacion,monto:0,formaPago:'efectivo'}]})}>+ Pago histórico</button>
        </section>
        <p className="text-lg font-bold">Saldo pendiente {formatPeso(saldo)}</p>
      </>}
      {error && <p role="alert" className="text-red-800">{error}</p>}
      {error.includes('Posible duplicado') && <label className="block"><input type="checkbox" checked={confirmar} onChange={e=>confirm(e.target.checked)}/> Verifiqué que es otra operación</label>}
      <div className="flex flex-wrap gap-3">
        <button disabled={!seleccion && saldo<0} className="rounded-lg bg-blue-800 px-4 py-2 text-white">{busy?'Guardando…':seleccion?'Vincular factura':'Guardar deuda'}</button>
        {!original&&!factura && <button disabled={saldo<0} id="otra" className={button}>Guardar y cargar otra</button>}
        <button type="button" className={button} onClick={()=>router.back()}>Cancelar</button>
      </div>
    </fieldset>
    {pendiente && <button type="button" disabled={busy} className={button} onClick={()=>guardar(false)}>Reintentar sin duplicar la deuda</button>}
  </form>
}

function Carga() {
  const params = useSearchParams()
  const id = params.get('id')
  const facturaId = params.get('facturaId') || undefined
  const f = useApiQuery<Factura>(facturaId?'/api/cobranzas/factura/'+facturaId:null)
  const q = useApiQuery<Externa[]>(id||facturaId?externasUrl:null)
  if(q.loading||f.loading||q.error||f.error) return <QueryState loading={q.loading||f.loading} error={q.error||f.error} retry={()=>{q.retry();f.retry()}}/>
  const d = q.data?.find(x=>x.id===(id||f.data?.deudaId))
  if(id&&!d) return <p>Deuda no disponible.</p>
  if(d && (facturaId || !d.editable)) return <DeudaDetalle deuda={d} gestion/>
  if(f.data?.anulada) return <p>Esta factura ya fue acreditada.</p>
  return <Formulario original={d} factura={f.data} facturaId={facturaId} deudas={q.data??[]}/>
}
export default function Page() { return <Suspense><Carga/></Suspense> }
