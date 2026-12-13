'use client'
import { useData } from '@/contexts/DataContext'
import { useRef, useState } from 'react'
import { useApiQuery, QueryState } from './QueryState'
import { api } from '@/lib/api'
import { dinero, DeudaPago } from '@/lib/cobranzas'

type Saldo={id:string;clienteNombre:string;disponible:number}
type Preview={version:string;disponible:number;deudas:DeudaPago[]}
export function SaldosCliente(){
 const {refrescarCobros}=useData()
 const [revision,setRevision]=useState(0);const query=useApiQuery<Saldo[]>('/api/saldos-cliente',revision)
 const [seleccion,setSeleccion]=useState<Saldo|null>(null);const [preview,setPreview]=useState<Preview|null>(null);const [busy,setBusy]=useState(false);const [error,setError]=useState('');const pending=useRef<object|null>(null);const [incierto,setIncierto]=useState(false);const gate=useRef(false)
 async function abrir(s:Saldo){if(gate.current)return;gate.current=true;setBusy(true);setError('');try{setSeleccion(s);setPreview(await api.post<Preview>(`/api/saldos-cliente/${s.id}/previsualizar`));pending.current=null;setIncierto(false)}catch(e){setError((e as Error).message)}finally{gate.current=false;setBusy(false)}}
 async function aplicar(){if(!seleccion||!preview||gate.current)return;gate.current=true;setBusy(true);setError('');pending.current??={operacionId:crypto.randomUUID(),version:preview.version,imputaciones:preview.deudas.filter(d=>d.aplicar>0).map(d=>({cobranzaId:d.cobranzaId,monto:d.aplicar}))};try{await api.post(`/api/saldos-cliente/${seleccion.id}/aplicar`,pending.current);pending.current=null;setSeleccion(null);setPreview(null);setIncierto(false);setRevision(n=>n+1);void refrescarCobros().catch(()=>{});window.dispatchEvent(new Event('work:saved'))}catch(e){if((e as {status?:number}).status&& (e as {status:number}).status<500){pending.current=null;setPreview(null);setIncierto(false)}else setIncierto(true);setError((e as Error).message)}finally{gate.current=false;setBusy(false)}}
 return <section className="space-y-3 rounded-xl border bg-green-50 p-4"><h2 className="font-bold">Saldo a favor de clientes</h2><QueryState loading={query.loading} error={query.error} retry={query.retry}/>{query.data?.map(s=><div className="flex flex-wrap justify-between gap-2" key={s.id}><span>{s.clienteNombre} · {dinero(s.disponible)}</span><button className="underline" disabled={busy||incierto} onClick={()=>abrir(s)}>Aplicar saldo a favor</button></div>)}{query.data?.length===0&&<p>No hay saldos disponibles.</p>}{seleccion&&preview&&<fieldset disabled={busy||incierto} className="space-y-2"><p>{seleccion.clienteNombre}: disponible {dinero(preview.disponible)}</p>{preview.deudas.map(d=><label className="block" key={d.cobranzaId}>Remito {d.nroRemito||'—'} · saldo {dinero(d.saldo)}<input aria-label="Importe a aplicar" className="ml-3 rounded border p-2" type="number" min="0" max={d.saldo} step="0.01" value={d.aplicar} onChange={e=>setPreview({...preview,deudas:preview.deudas.map(x=>x.cobranzaId===d.cobranzaId?{...x,aplicar:Number(e.target.value)}:x)})}/></label>)}</fieldset>}{preview&&<button className="rounded border bg-white px-4 py-2" disabled={busy||!preview.deudas.some(d=>d.aplicar>0)} onClick={aplicar}>{incierto?'Reintentar aplicación':'Confirmar aplicación sin nuevo ingreso'}</button>}{error&&<p role="alert" className="text-red-800">{error}</p>}</section>
}
