import { apiFetch } from './api'
import { useEffect, useState } from 'react'
import { Alert } from '@mantine/core'

export type College = { id: string; name: string; code: string; roles: string[] }

export default function CollegeMemberships({ userId, onSelect }: { userId: string; onSelect: (college: College | undefined) => void }) {
  const [colleges, setColleges] = useState<College[]>([])
  const [selected, setSelected] = useState('')
  const key = 'lota:college:' + userId
  const [loaded, setLoaded] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    const abort = new AbortController()
    apiFetch('/api/colleges', { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async response => {
        if (!response.ok) throw new Error('Unable to load colleges.')
        return await response.json() as College[]
      })
      .then(items => {
        if (abort.signal.aborted) return
        const preferred = sessionStorage.getItem(key)
        const current = items.find(c => c.id === preferred && c.roles.length)
          ?? items.find(c => c.roles.length) ?? items[0]
        if (current) sessionStorage.setItem(key, current.id)
        setColleges(items)
        setSelected(current?.id ?? '')
        onSelect(current)
        setLoaded(true)
      })
      .catch(cause => { if (!abort.signal.aborted) { setError(cause instanceof Error ? cause.message : 'Unable to load colleges.'); setLoaded(true) } })
    return () => abort.abort()
  }, [key, onSelect])

  if (error) return <Alert color="red">{error}</Alert>
  if (!loaded) return null
  if (colleges.length === 0) return <span>No colleges assigned</span>
  if (colleges.length === 1) return <span className="college-name">{colleges[0].name} ({colleges[0].code})</span>
  return <label className="college-switcher">College
    <select value={selected} onChange={event => { sessionStorage.setItem(key, event.target.value); setSelected(event.target.value); onSelect(colleges.find(college => college.id === event.target.value)) }}>
      {colleges.map(college => <option key={college.id} value={college.id}>{college.name} ({college.code})</option>)}
    </select>
  </label>
}
