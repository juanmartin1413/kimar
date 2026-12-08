'use client'
import { useSearchParams } from 'next/navigation'
import { useEffect } from 'react'
export function useListState(key: string, fallback = ''): [string, (value: string | ((previous: string) => string)) => void] {
  const params = useSearchParams()
  const value = params.get(key) ?? fallback
  return [value, next => {
    const url = new URL(window.location.href)
    const current = url.searchParams.get(key) ?? fallback
    url.searchParams.set(key, typeof next === 'function' ? next(current) : next)
    window.history.replaceState(null, '', url.pathname + url.search + url.hash)
  }]
}
export function useListScroll() {
  useEffect(() => {
    const key = 'work-scroll:' + location.pathname + location.search + location.hash
    const value = sessionStorage.getItem(key)
    const main = document.querySelector('main')
    if (!value || !main) return
    const restore = () => { main.scrollTop = Number(value) }
    restore()
    const observer = new ResizeObserver(restore)
    Array.from(main.children).forEach(child => observer.observe(child))
    const stop = () => { observer.disconnect(); sessionStorage.removeItem(key) }
    main.addEventListener('pointerdown', stop, { once: true }); main.addEventListener('wheel', stop, { once: true })
    const timer = setTimeout(stop, 3000)
    return () => { clearTimeout(timer); observer.disconnect(); main.removeEventListener('pointerdown', stop); main.removeEventListener('wheel', stop) }
  }, [])
}
