import { Suspense } from 'react'
import { FacturaLibreForm } from '@/components/interno/FacturaLibreForm'

export default function NuevaFacturaLibrePage() {
  return <Suspense fallback={<p>Cargando formulario…</p>}><FacturaLibreForm /></Suspense>
}
