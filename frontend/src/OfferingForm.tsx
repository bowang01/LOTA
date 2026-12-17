import { useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, FormControl, InputLabel, MenuItem, Select, Stack, Typography } from './ui'

type Course = { id: string; courseCode: string; courseName: string; isActive: boolean }
type Trimester = { id: string; academicYear: number; trimesterNumber: number }
type Tutor = { id: string; firstName: string; lastName: string }
export type OfferingToEdit = { id: string; courseId: string; trimesterId: string; tutorId: string | null }

export default function OfferingForm({ collegeId, editing, onSaved, onCancel }: { collegeId: string; editing?: OfferingToEdit; onSaved: () => void; onCancel: () => void }) {
  const [courses, setCourses] = useState<Course[]>([]); const [trimesters, setTrimesters] = useState<Trimester[]>([]); const [tutors, setTutors] = useState<Tutor[]>([])
  const [courseId, setCourseId] = useState(editing?.courseId ?? ''); const [trimesterId, setTrimesterId] = useState(editing?.trimesterId ?? '')
  const [tutorId, setTutorId] = useState(editing?.tutorId ?? '')
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const base = `/api/colleges/${encodeURIComponent(collegeId)}/workspace`
  useEffect(() => {
    const abort = new AbortController()
    Promise.all(['courses', 'trimesters', 'tutors'].map(async path => {
      const response = await fetch(`${base}/${path}`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      if (!response.ok) throw new Error('Unable to load offering options.')
      return response.json()
    })).then(([c, t, u]) => { setCourses(c as Course[]); setTrimesters(t as Trimester[]); setTutors(u as Tutor[]) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base])
  async function save(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`${base}/offerings${editing ? `/${encodeURIComponent(editing.id)}` : ''}`, {
        method: editing ? 'PUT' : 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ courseId, trimesterId, tutorId: tutorId || null }),
      })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to save offering.')
      }
      setCourseId(''); setTrimesterId(''); setTutorId(''); onSaved()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save offering.') }
    finally { setBusy(false) }
  }
  return <Stack component="form" spacing={2} onSubmit={save}>
    <Typography variant="h6">{editing ? 'Edit course offering' : 'Create course offering'}</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <FormControl required><InputLabel id="offering-course">Course</InputLabel><Select labelId="offering-course" label="Course" value={courseId} onChange={e => setCourseId(e.target.value)}>{courses.filter(c => c.isActive).map(c => <MenuItem key={c.id} value={c.id}>{c.courseCode} — {c.courseName}</MenuItem>)}</Select></FormControl>
    <FormControl required><InputLabel id="offering-trimester">Trimester</InputLabel><Select labelId="offering-trimester" label="Trimester" value={trimesterId} onChange={e => setTrimesterId(e.target.value)}>{trimesters.map(t => <MenuItem key={t.id} value={t.id}>{t.academicYear} / {t.trimesterNumber}</MenuItem>)}</Select></FormControl>
    <FormControl><InputLabel id="offering-tutor">Tutor</InputLabel><Select labelId="offering-tutor" label="Tutor" value={tutorId} onChange={e => setTutorId(e.target.value)}><MenuItem value="">Unassigned</MenuItem>{tutors.map(t => <MenuItem key={t.id} value={t.id}>{t.firstName} {t.lastName}</MenuItem>)}</Select></FormControl>
    <Button type="submit" variant="contained" disabled={busy || !courseId || !trimesterId}>{editing ? 'Save offering' : 'Create offering'}</Button>
    {editing && <Button type="button" disabled={busy} onClick={onCancel}>Cancel editing</Button>}
  </Stack>
}
