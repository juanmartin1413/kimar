'use client'
import { ReactNode, useEffect, useRef } from 'react'
import { useRouter, useSearchParams } from 'next/navigation'
import { safeReturn } from '@/lib/workNavigation'
import { useAuth } from '@/contexts/AuthContext'

export function useWorkReturn(fallback: string) {
  const router = useRouter(); const params = useSearchParams()
  const href = safeReturn(params.get('returnTo'), fallback)
  return { href, back: () => router.push(href) }
}
export function WorkPage({ title, fallback, children, editable = false, busy = false, permiso = 'gestion' }: { title: string; fallback: string; children: ReactNode; editable?: boolean; busy?: boolean; permiso?: 'gestion' | 'clientes' }) {
  const { canManageData, canGestionarClientes } = useAuth()
  const { back } = useWorkReturn(fallback)
  const dirty = useRef(false)
  useEffect(() => { document.querySelector('main')?.scrollTo(0, 0) }, [])
  useEffect(() => {
    const saved = () => { dirty.current = false }
    const leave = (e: BeforeUnloadEvent) => { if (dirty.current || busy) { e.preventDefault(); e.returnValue = '' } }
    const click = (e: MouseEvent) => {
      const link = (e.target as HTMLElement).closest('a[href]') as HTMLAnchorElement | null
      if (!link || link.target === '_blank' || link.hasAttribute('download') || e.ctrlKey || e.metaKey || link.href === location.href) return
      if ((dirty.current || busy) && (busy || !window.confirm('Tenés cambios sin guardar. ¿Salir de esta página?'))) { e.preventDefault(); e.stopImmediatePropagation() }
    }
    window.addEventListener('beforeunload', leave); window.addEventListener('work:saved', saved); document.addEventListener('click', click, true)
    return () => { window.removeEventListener('beforeunload', leave); window.removeEventListener('work:saved', saved); document.removeEventListener('click', click, true) }
  }, [busy])
  if (!(permiso === 'clientes' ? canGestionarClientes : canManageData)) return <p>No tenés permiso para acceder a esta operación.</p>
  return <section className="mx-auto w-full max-w-6xl space-y-6 pb-6" onClickCapture={e => { if (editable && (e.target as HTMLElement).closest('[data-work-change]')) dirty.current = true }} onChangeCapture={() => { if (editable) dirty.current = true }}>
    <header className="space-y-3"><button type="button" disabled={busy} className="text-sm font-semibold text-blue-800 disabled:opacity-50" onClick={() => { if (!dirty.current || window.confirm('Tenés cambios sin guardar. ¿Salir de esta página?')) back() }}>← Volver</button><h1 className="text-2xl font-bold text-slate-900">{title}</h1></header>
    {children}
  </section>
}
export function WorkActions({ children }: { children: ReactNode }) {
  return <div className="sticky bottom-0 z-10 flex flex-wrap items-center justify-end gap-3 border-t bg-white p-4 shadow-sm">{children}</div>
}
