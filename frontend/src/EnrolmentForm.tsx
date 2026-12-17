import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, FormControl, InputLabel, MenuItem, Paper, Select, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from './ui'

type Student = { id: string; firstName: string; lastName: string; email: string; studentNo: string | null }
type Enrolment = { id: string; studentId: string; firstName: string; lastName: string; email: string; studentNo: string | null }

export default function EnrolmentForm({ collegeId, offeringId, onClose }: { collegeId: string; offeringId: string; onClose: () => void }) {
  const [students, setStudents] = useState<Student[]>([]); const [enrolments, setEnrolments] = useState<Enrolment[]>([])
  const [studentId, setStudentId] = useState(''); const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const [formOpen, setFormOpen] = useState(false)
  const base = `/api/colleges/${encodeURIComponent(collegeId)}/workspace`
  const enrolledPath = `${base}/offerings/${encodeURIComponent(offeringId)}/students`
  const load = useCallback(async () => {
    const [a, b] = await Promise.all([fetch(`${base}/students`, { credentials: 'same-origin', cache: 'no-store' }), fetch(enrolledPath, { credentials: 'same-origin', cache: 'no-store' })])
    if (!a.ok || !b.ok) throw new Error('Unable to load students.')
    setStudents(await a.json() as Student[]); setEnrolments(await b.json() as Enrolment[])
  }, [base, enrolledPath])
  useEffect(() => {
    const controller = new AbortController()
    Promise.all([`${base}/students`, enrolledPath].map(path => fetch(path, { credentials: 'same-origin', cache: 'no-store', signal: controller.signal }).then(r => { if (!r.ok) throw new Error('Unable to load students.'); return r.json() })))
      .then(([a, b]) => { setStudents(a as Student[]); setEnrolments(b as Enrolment[]) })
      .catch(e => { if (!controller.signal.aborted) setError(e.message) })
    return () => controller.abort()
  }, [base, enrolledPath])
  async function enrol(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(enrolledPath, { method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ studentId }) })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to enrol student.')
      }
      setStudentId(''); setFormOpen(false); await load()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to enrol student.') }
    finally { setBusy(false) }
  }
  async function remove(student: Enrolment) {
    if (!window.confirm(`Remove ${student.firstName} ${student.lastName} from this course offering?`)) return
    setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`${enrolledPath}/${encodeURIComponent(student.studentId)}`, { method: 'DELETE', credentials: 'same-origin', headers: { 'X-CSRF-TOKEN': token } })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to remove enrolment.')
      }
      await load()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to remove enrolment.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    <Typography variant="h6">Enrolled students</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>Student number</TableCell><TableCell>Name</TableCell><TableCell>Email</TableCell><TableCell>Action</TableCell></TableRow></TableHead>
      <TableBody>{enrolments.map(s => <TableRow key={s.id}><TableCell>{s.studentNo ?? '—'}</TableCell><TableCell>{s.firstName} {s.lastName}</TableCell><TableCell>{s.email}</TableCell><TableCell><Button disabled={busy} onClick={() => remove(s)}>Remove</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>
    {!formOpen && <div><Button variant="contained" onClick={() => setFormOpen(true)}>Enrol student</Button></div>}
    {formOpen && <Stack component="form" spacing={2} onSubmit={enrol}>
      <FormControl required><InputLabel id="enrol-student">Student</InputLabel><Select labelId="enrol-student" label="Student" value={studentId} onChange={e => setStudentId(e.target.value)}>{students.filter(s => !enrolments.some(enrolment => enrolment.studentId === s.id)).map(s => <MenuItem key={s.id} value={s.id}>{s.firstName} {s.lastName} ({s.email})</MenuItem>)}</Select></FormControl>
      <Button type="submit" variant="contained" disabled={busy || !studentId}>Enrol student</Button>
      <Button type="button" disabled={busy} onClick={() => { setStudentId(''); setFormOpen(false) }}>Cancel</Button>
    </Stack>}
    <Button type="button" onClick={onClose}>Close students</Button>
  </Stack>
}
