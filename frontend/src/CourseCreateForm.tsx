import { useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, FormControl, InputLabel, MenuItem, Select, Stack, TextField, Typography } from './ui'

type Qualification = { id: string; qualificationName: string; isActive: boolean }
export type CourseToEdit = { id: string; courseName: string; courseCode: string; description: string; qualificationId: string | null }
export default function CourseCreateForm({ collegeId, onCreated, editing, onCancel }: { collegeId: string; onCreated: () => void; editing?: CourseToEdit; onCancel: () => void }) {
  const [qualifications, setQualifications] = useState<Qualification[]>([])
  const [name, setName] = useState(editing?.courseName ?? ''); const [code, setCode] = useState(editing?.courseCode ?? '')
  const [description, setDescription] = useState(editing?.description ?? ''); const [qualificationId, setQualificationId] = useState(editing?.qualificationId ?? '')
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  useEffect(() => {
    const abort = new AbortController()
    fetch(`/api/colleges/${encodeURIComponent(collegeId)}/workspace/qualifications`, { credentials: 'same-origin', signal: abort.signal, cache: 'no-store' })
      .then(async r => { if (!r.ok) throw new Error('Unable to load qualifications.'); return await r.json() as Qualification[] })
      .then(setQualifications).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [collegeId])
  async function create(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const path = `/api/colleges/${encodeURIComponent(collegeId)}/workspace/courses${editing ? `/${encodeURIComponent(editing.id)}` : ''}`
      const result = await fetch(path, {
        method: editing ? 'PUT' : 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ name, code, description, qualificationId }),
      })
      if (!result.ok) {
        const data = await result.json().catch(() => null) as { message?: string } | null
        throw new Error(data?.message ?? 'Unable to save course.')
      }
      setName(''); setCode(''); setDescription(''); setQualificationId(''); onCreated()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save course.') }
    finally { setBusy(false) }
  }
  return <Stack component="form" onSubmit={create} spacing={2}>
    <Typography variant="h6">{editing ? 'Edit course' : 'Create course'}</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <TextField label="Course name" required value={name} onChange={e => setName(e.target.value)} slotProps={{ htmlInput: { maxLength: 100 } }} />
    <TextField label="Course code" required value={code} onChange={e => setCode(e.target.value)} slotProps={{ htmlInput: { maxLength: 50 } }} />
    <TextField label="Description" value={description} onChange={e => setDescription(e.target.value)} slotProps={{ htmlInput: { maxLength: 255 } }} />
    <FormControl required><InputLabel id="course-qualification">Qualification</InputLabel><Select labelId="course-qualification" label="Qualification" value={qualificationId} onChange={e => setQualificationId(e.target.value)}>{qualifications.filter(q => q.isActive).map(q => <MenuItem key={q.id} value={q.id}>{q.qualificationName}</MenuItem>)}</Select></FormControl>
    <Button type="submit" variant="contained" disabled={busy || !qualificationId}>{editing ? 'Save course' : 'Create course'}</Button>
    {editing && <Button type="button" onClick={onCancel} disabled={busy}>Cancel editing</Button>}
  </Stack>
}
