'use client'
import { useEffect, useState } from 'react'
import { Camera, ImagePlus, Trash2 } from 'lucide-react'

export function FotosRecepcion({ files, onChange, disabled }: { files: File[]; onChange: (files: File[]) => void; disabled: boolean }) {
  const [urls, setUrls] = useState<string[]>([])
  const [error, setError] = useState('')
  useEffect(() => {
    const next = files.map(file => URL.createObjectURL(file))
    setUrls(next)
    return () => next.forEach(url => URL.revokeObjectURL(url))
  }, [files])
  function agregar(selected: FileList | null) {
    if (!selected || disabled) return
    const added = Array.from(selected)
    if (added.some(f => !f.type.startsWith('image/') || !f.size)) { setError('Seleccioná imágenes válidas.'); return }
    if (files.length + added.length > 10) { setError('Podés adjuntar hasta 10 fotos.'); return }
    setError(''); onChange([...files, ...added])
  }
  return <fieldset disabled={disabled} className="space-y-3 sm:col-span-2">
    <legend className="mb-2 text-sm font-medium">Fotos del pago (opcional)</legend>
    <div className="grid gap-2 sm:grid-cols-2">
      <label className="relative flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-lg border border-blue-300 bg-blue-50 px-3 py-3 text-sm font-medium text-blue-900 focus-within:ring-2 focus-within:ring-blue-600">
        <Camera className="h-5 w-5 shrink-0" aria-hidden="true" />Tomar foto (cámara)
        <input aria-label="Tomar foto con la cámara" className="absolute inset-0 h-full w-full cursor-pointer opacity-0" type="file" accept="image/*" capture="environment" onChange={e => { agregar(e.target.files); e.target.value = '' }} />
      </label>
      <label className="relative flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-3 py-3 text-sm font-medium focus-within:ring-2 focus-within:ring-blue-600">
        <ImagePlus className="h-5 w-5 shrink-0" aria-hidden="true" />Adjuntar fotos (galería)
        <input aria-label="Adjuntar fotos desde la galería" className="absolute inset-0 h-full w-full cursor-pointer opacity-0" type="file" accept="image/*" multiple onChange={e => { agregar(e.target.files); e.target.value = '' }} />
      </label>
    </div>
    <p className="text-xs text-slate-500">Hasta 10 fotos, 8 MB por foto después de comprimir. Podés eliminar cada una antes de guardar.</p>
    {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">{files.map((file, index) => <div key={urls[index] || index} className="overflow-hidden rounded-lg border bg-slate-50 p-3">
      {urls[index] && <img src={urls[index]} alt={`Foto ${index + 1}: ${file.name}`} className="h-40 w-full rounded object-contain" />}
      <p className="my-2 truncate text-sm" title={file.name}>{file.name}</p>
      <button type="button" aria-label={`Eliminar foto ${index + 1}`} onClick={() => onChange(files.filter((_, i) => i !== index))} className="flex min-h-11 w-full items-center justify-center gap-2 rounded-lg border border-red-200 bg-white px-3 py-2 text-sm font-medium text-red-700 hover:bg-red-50 disabled:opacity-50"><Trash2 className="h-4 w-4" aria-hidden="true" />Eliminar</button>
    </div>)}</div>
  </fieldset>
}
