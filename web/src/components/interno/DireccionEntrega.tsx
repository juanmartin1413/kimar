import type { Cliente } from '@/lib/types'

export function DireccionEntrega({ cliente, valor, guardada, onChange }: {
  cliente?: Cliente
  valor: string
  guardada?: string
  onChange: (direccion: string) => void
}) {
  if (!cliente) return null
  const calle = [cliente.calle, cliente.altura].map(s => s?.trim()).filter(Boolean).join(' ')
  const principal = calle && [calle, cliente.localidad, cliente.provincia, cliente.codigoPostal]
    .map(s => s?.trim()).filter(Boolean).join(', ')
  const opciones = [principal, ...(cliente.direccionesAlternativas ?? []), guardada]
    .filter((s): s is string => !!s)
    .filter((s, i, todas) => todas.findIndex(d => d?.toLowerCase() === s.toLowerCase()) === i)
  if (opciones.length < 2) return null
  return (
    <label className="block text-sm font-medium">Dirección de entrega *
      <select required value={valor} onChange={e => onChange(e.target.value)}
        className="mt-1 block w-full rounded-lg border bg-white px-3 py-2">
        <option value="">Elegí el destino de este pedido</option>
        {opciones.map(d => <option key={d} value={d}>{d}</option>)}
      </select>
    </label>
  )
}
