'use client'
import { useState } from 'react'
import { Grupo, gruposUrl } from '@/lib/deudas'
import { Cliente } from '@/lib/types'
import { api } from '@/lib/api'
import { formatPesoFiscal as formatPeso } from '@/lib/format'

export function GruposCobranza({grupos,clientes,saldo,actualizar,seleccionar,seleccion}:{
  grupos:Grupo[]; clientes:Cliente[]; saldo:(id:string)=>number; actualizar:()=>void
  seleccionar:(id:string)=>void; seleccion:string
}) {
  const [edit,set] = useState<{id?:string;nombre:string;clientes:string[]}|null>(null)
  const [error,show] = useState('')
  const [busy,lock] = useState(false)
  const [buscar,filtrar] = useState('')
  const grupo = grupos.find(g=>g.id===seleccion)
  const button = 'rounded-lg border px-3 py-2 font-semibold text-blue-800'
  async function guardar() {
    if(!edit || busy) return
    lock(true)
    try {
      const {id} = await api.post<{id:string}>(gruposUrl,edit)
      set(null)
      actualizar()
      seleccionar(id)
    } catch(e) {show(e instanceof Error?e.message:'No se pudo guardar.')}
    finally {lock(false)}
  }
  return <section className="space-y-3 rounded-xl border bg-white p-4 text-sm">
    <div className="flex flex-wrap items-center gap-3">
      <h2 className="font-bold">Grupos de cobranza</h2>
      <select aria-label="Grupo de cobranza" className="rounded-lg border p-2" value={seleccion} onChange={e=>seleccionar(e.target.value)}>
        <option value="">Todos los clientes</option>
        {grupos.map(g=><option key={g.id} value={g.id}>{g.nombre}</option>)}
      </select>
      <button className={button} onClick={()=>{show('');filtrar('');set({nombre:'',clientes:[]})}}>+ Nuevo grupo</button>
      {grupo && <button className={button} onClick={()=>{show('');filtrar('');set({id:grupo.id,nombre:grupo.nombre,clientes:grupo.clientes})}}>Editar grupo</button>}
    </div>
    {grupo && <div className="space-y-1">
      {grupo.clientes.map(id=><p key={id} className="flex justify-between gap-3 border-b py-1">{clientes.find(c=>c.id===id)?.nombre}<span>{formatPeso(saldo(id))}</span></p>)}
      <p>A favor del grupo {formatPeso(grupo.saldoAFavor)} · Recepciones pendientes {formatPeso(grupo.pendienteRecepcion)}</p>
      <p className="text-lg font-bold">Saldo de {grupo.nombre} · {formatPeso(grupo.clientes.reduce((s,id)=>s+saldo(id),0)-grupo.saldoAFavor)}</p>
    </div>}
    {edit && <fieldset disabled={busy} className="space-y-3">
      <input className="w-full rounded-lg border p-2" placeholder="Nombre del grupo" value={edit.nombre} maxLength={150} onChange={e=>set({...edit,nombre:e.target.value})}/>
      <input className="w-full rounded-lg border p-2" placeholder="Buscar local" value={buscar} onChange={e=>filtrar(e.target.value)}/>
      <div className="grid max-h-64 gap-2 overflow-y-auto sm:grid-cols-2">
        {clientes.filter(c=>(c.activo||edit.clientes.includes(c.id)) && c.nombre.toLowerCase().includes(buscar.toLowerCase())).map(c=>{
          const otro=grupos.find(g=>g.id!==edit.id && g.clientes.includes(c.id))
          return <label key={c.id}><input type="checkbox" disabled={!!otro} checked={edit.clientes.includes(c.id)} onChange={e=>set({...edit,clientes:e.target.checked?[...edit.clientes,c.id]:edit.clientes.filter(id=>id!==c.id)})}/> {c.nombre} {otro&&' · '+otro.nombre}</label>
        })}
      </div>
      {error&&<p role="alert" className="text-red-800">{error}</p>}
      <button className={button} onClick={guardar}>Guardar grupo ({edit.clientes.length})</button>
      <button className={button} onClick={()=>set(null)}>Cancelar</button>
    </fieldset>}
  </section>
}
