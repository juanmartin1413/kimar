'use client'
import { useParams } from 'next/navigation'
import Link from 'next/link'
import { useState } from 'react'
import { useAuth } from '@/contexts/AuthContext'
import { api } from '@/lib/api'
import { ComprobanteFiscal, fiscalLabels } from '@/lib/facturacion'
import { WorkPage, useWorkReturn } from './WorkPage'
import { QueryState, useApiQuery } from './QueryState'
import { FacturaResumen } from './FacturaEditor'
import { PdfButton } from './PdfButton'
import { EnviosComprobante } from './EnviosComprobante'
export default function FiscalDetailPage() {
  const { id } = useParams<{ id: string }>(); const { canManageData } = useAuth(); const [error, setError] = useState('')
  const query = useApiQuery<ComprobanteFiscal>(canManageData ? '/api/facturacion/' + id : null)
  const { href: returnTo } = useWorkReturn('/interno/facturacion')
  const detailHref = (id: string) => '/interno/facturacion/' + id + '?returnTo=' + encodeURIComponent(returnTo)
  const c = query.data
  const related = useApiQuery<{ relacionados: ComprobanteFiscal[] }>(canManageData && c?.numeroCompleto ? '/api/facturacion?todasFechas=true&numero=' + encodeURIComponent(c.numeroCompleto) : null)
  return <WorkPage title="Detalle del comprobante" fallback="/interno/facturacion"><QueryState loading={query.loading} error={query.error} retry={query.retry}>{c && <>
    <p>{fiscalLabels[c.estado] || c.estado} · {c.origen === 'libre' ? 'Factura libre' : 'Asociada a venta'}</p>
    <FacturaResumen comprobante={c} detalle />
    {c.estado === 'autorizado' && <EnviosComprobante key={c.id} c={c} />}
    {c.motivo && <p>Motivo: {c.motivo}</p>}{c.efectoComercial && <p>Efecto: {c.efectoComercial.replaceAll('_', ' ')}</p>}
    {c.pdfDisponible && <PdfButton onClick={() => api.download('/api/facturacion/' + id + '/pdf', (c.numeroCompleto || 'Comprobante') + '.pdf').catch(e => setError(e.message))} />}
    {error && <p role="alert">{error}</p>}
    <nav aria-label="Comprobantes relacionados" className="flex flex-wrap gap-4 text-blue-800 underline">
      {c.comprobanteOrigenId && <Link href={detailHref(c.comprobanteOrigenId)}>Ver factura acreditada</Link>}
      {c.reemplazaId && <Link href={detailHref(c.reemplazaId)}>Ver factura reemplazada</Link>}
      {related.data?.relacionados.filter(r => r.comprobanteOrigenId === id || r.reemplazaId === id).map(r => <Link key={r.id} href={detailHref(r.id)}>{r.tipo === 3 ? 'Nota de crédito' : 'Reemplazo'} · {r.numeroCompleto || fiscalLabels[r.estado]}</Link>)}
    </nav><QueryState error={related.error} retry={related.retry} />
  </>}</QueryState></WorkPage>
}
