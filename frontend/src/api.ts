const storageKey = 'lota:visitor'

export function inVisitorMode() {
  return sessionStorage.getItem(storageKey) === '1'
}

export function setVisitorMode(enabled: boolean) {
  if (enabled) sessionStorage.setItem(storageKey, '1')
  else sessionStorage.removeItem(storageKey)
}

export function apiUrl(path: string) {
  return inVisitorMode() && path.startsWith('/api/') ? '/visitor' + path : path
}

export function apiFetch(path: string, options?: RequestInit) {
  return fetch(apiUrl(path), options)
}
