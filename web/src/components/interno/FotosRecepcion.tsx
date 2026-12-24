'use client'
import { useEffect, useState } from 'react'
import { Camera, ImagePlus, Trash2 } from 'lucide-react'

export function PdfRecepcion({ url, nombre }: { url: string; nombre: string }) {
  return <div className="flex flex-wrap items-center gap-3 rounded border bg-white p-3">
    <span className="rounded bg-red-100 px-2 py-1 text-xs font-bold text-red-800">PDF</span>
    <a href={url} target="_blank" rel="noopener noreferrer" className="text-blue-800 underline">Abrir PDF</a>
    <a href={url} download={nombre} className="text-blue-800 underline">Descargar</a>
  </div>
}

export function PdfGuardado({ contenido, nombre }: { contenido: string; nombre: string }) {
  const [url, setUrl] = useState('')
  useEffect(() => {
    const binary = atob(contenido)
    const bytes = new Uint8Array(binary.length)
    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i)
    const blobUrl = URL.createObjectURL(new Blob([bytes], { type: 'application/pdf' }))
    setUrl(blobUrl)
    return () => URL.revokeObjectURL(blobUrl)
  }, [contenido])
  return url ? <PdfRecepcion url={url} nombre={nombre} /> : null
}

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
    const added = Array.from(selected, f =>
      (!f.type || f.type === 'application/octet-stream') && f.name.toLowerCase().endsWith('.pdf')
        ? new File([f], f.name, { type: 'application/pdf' }) : f)
    if (added.some(f => !f.size || (!f.type.startsWith('image/') && f.type !== 'application/pdf'))) {
      setError('Seleccioná imágenes o PDF válidos.'); return
    }
    if (added.some(f => f.type === 'application/pdf' && f.size > 8 * 1024 * 1024)) {
      setError('Cada PDF puede pesar hasta 8 MB.'); return
    }
    if (files.length + added.length > 10) { setError('Podés adjuntar hasta 10 archivos.'); return }
    setError(''); onChange([...files, ...added])
  }
  return <fieldset disabled={disabled} className="space-y-3 sm:col-span-2">
    <legend className="mb-2 text-sm font-medium">Archivos del pago (opcional)</legend>
    <div className="grid gap-2 sm:grid-cols-2">
      <label className="relative flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-lg border border-blue-300 bg-blue-50 px-3 py-3 text-sm font-medium text-blue-900 focus-within:ring-2 focus-within:ring-blue-600">
        <Camera className="h-5 w-5 shrink-0" aria-hidden="true" />Tomar foto (cámara)
        <input aria-label="Tomar foto con la cámara" className="absolute inset-0 h-full w-full cursor-pointer opacity-0" type="file" accept="image/*" capture="environment" onChange={e => { agregar(e.target.files); e.target.value = '' }} />
      </label>
      <label className="relative flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-3 py-3 text-sm font-medium focus-within:ring-2 focus-within:ring-blue-600">
        <ImagePlus className="h-5 w-5 shrink-0" aria-hidden="true" />Adjuntar imágenes o PDF
        <input aria-label="Adjuntar imágenes o PDF desde la galería" className="absolute inset-0 h-full w-full cursor-pointer opacity-0" type="file" accept="image/*,application/pdf,.pdf" multiple onChange={e => { agregar(e.target.files); e.target.value = '' }} />
      </label>
    </div>
    <p className="text-xs text-slate-500">Hasta 10 archivos, 8 MB por archivo. Solo se comprimen las imágenes. Podés eliminar cada archivo antes de guardar.</p>
    {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">{files.map((file, index) => <div key={urls[index] || index} className="overflow-hidden rounded-lg border bg-slate-50 p-3">
      {urls[index] && (file.type === 'application/pdf' ? <PdfRecepcion url={urls[index]} nombre={file.name} /> : <img src={urls[index]} alt={`Foto ${index + 1}: ${file.name}`} className="h-40 w-full rounded object-contain" />)}
      <p className="my-2 truncate text-sm" title={file.name}>{file.name}</p>
      <button type="button" aria-label={`Eliminar archivo ${index + 1}`} onClick={() => onChange(files.filter((_, i) => i !== index))} className="flex min-h-11 w-full items-center justify-center gap-2 rounded-lg border border-red-200 bg-white px-3 py-2 text-sm font-medium text-red-700 hover:bg-red-50 disabled:opacity-50"><Trash2 className="h-4 w-4" aria-hidden="true" />Eliminar</button>
    </div>)}</div>
  </fieldset>
}
