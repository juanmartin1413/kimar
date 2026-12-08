export function safeReturn(value: string | null, fallback: string) {
  if (!value || !value.startsWith('/interno/') || value.includes('\\') || /[\r\n]/.test(value)) return fallback
  try { const url = new URL(value, 'https://local.invalid'); return url.origin === 'https://local.invalid' && url.pathname.startsWith('/interno/') ? url.pathname + url.search + url.hash : fallback } catch { return fallback }
}
export function workHref(path: string) {
  const current = window.location.pathname + window.location.search + window.location.hash
  sessionStorage.setItem('work-scroll:' + current, String(document.querySelector('main')?.scrollTop || 0))
  return path + (path.includes('?') ? '&' : '?') + 'returnTo=' + encodeURIComponent(current)
}
export function markWorkSaved() { window.dispatchEvent(new Event('work:saved')) }
