import { useEffect, useState } from 'react'
import { apiFetch } from './api'

export type Outcome = { id?: string; loName: string; description: string }
export type Course = {
  id: string; expectedAssessmentCount: number; courseName: string; courseCode: string; description: string; isActive: boolean
  qualificationId: string | null; qualificationName: string | null; level: number; outcomes: Outcome[]
}
export type Qualification = { id: string; qualificationName: string; qualificationType: string; level: number; isActive: boolean }
export type Term = { id: string; academicYear: number; trimesterNumber: number }
export type Offering = Term & {
  expectedAssessmentCount: number; courseId: string; courseCode: string; courseName: string; trimesterId: string; tutorId: string | null; tutorName: string | null
}
export type Person = { id: string; firstName: string; lastName: string; email: string; studentNo?: string }
export type Report = { created: number; errors: string[] }
export const termName = (t: Term) => t.academicYear + ' - Trimester ' + t.trimesterNumber
export const courseName = (c: Course | Offering) => c.courseCode + ' — ' + c.courseName
export const personName = (s: Person) => [s.firstName, s.lastName].filter(Boolean).join(' ') || s.email
export const qualificationOptions = (items: Qualification[]) => items.filter(q => q.isActive).map(q => ({
  value: q.id, label: 'Level ' + q.level + ' (' + (q.qualificationType || 'N/A') + ') - ' + q.qualificationName,
}))
export const matches = (text: string, term: string) => text.toLowerCase().includes(term.trim().toLowerCase())

export function useRecords<T>(path: string, version = 0) {
  const [result, setResult] = useState<{ key: string; data: T[]; error?: string }>()
  const key = path + '#' + version
  useEffect(() => {
    if (!path) return
    const abort = new AbortController()
    apiFetch(path, { cache: 'no-store', signal: abort.signal })
      .then(async response => {
        if (!response.ok) throw new Error('Unable to load records. Check your access and try again.')
        const data = await response.json()
        if (!abort.signal.aborted) setResult({ key, data })
      }).catch(e => { if (!abort.signal.aborted) setResult({ key, data: [], error: e.message }) })
    return () => abort.abort()
  }, [key, path])
  return result?.key === key ? { ...result, loading: false } : { data: [] as T[], loading: !!path, error: '' }
}

export async function write(path: string, method: string, body?: object) {
  const csrf = await apiFetch('/api/auth/csrf', { cache: 'no-store' })
  if (!csrf.ok) throw new Error('Unable to obtain a security token.')
  const { token } = await csrf.json()
  const headers = new Headers({ 'X-CSRF-TOKEN': token })
  if (!(body instanceof FormData)) headers.set('Content-Type', 'application/json')
  const response = await apiFetch(path, { method, headers, body: body instanceof FormData ? body : JSON.stringify(body) })
  if (!response.ok) {
    const details = await response.json().catch(() => null)
    throw new Error(details?.message || Object.values(details?.errors ?? {}).flat().join(' ') || 'Unable to save changes. Refresh and try again.')
  }
  return response
}
