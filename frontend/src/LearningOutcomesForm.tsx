import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from './ui'

type Outcome = { id: string; loName: string; description: string }
export default function LearningOutcomesForm({ collegeId, courseId, onClose }: { collegeId: string; courseId: string; onClose: () => void }) {
  const [outcomes, setOutcomes] = useState<Outcome[]>([]); const [editing, setEditing] = useState<Outcome>()
  const [name, setName] = useState(''); const [description, setDescription] = useState('')
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const [formOpen, setFormOpen] = useState(false)
  const base = `/api/colleges/${encodeURIComponent(collegeId)}/courses/${encodeURIComponent(courseId)}/learning-outcomes`
  const load = useCallback(async () => {
    const response = await fetch(base, { credentials: 'same-origin', cache: 'no-store' })
    if (!response.ok) throw new Error('Unable to load learning outcomes.')
    setOutcomes(await response.json() as Outcome[])
  }, [base])
  useEffect(() => {
    const abort = new AbortController()
    fetch(base, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load learning outcomes.'); return await r.json() as Outcome[] })
      .then(setOutcomes).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base])
  async function save(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`${base}${editing ? `/${encodeURIComponent(editing.id)}` : ''}`, { method: editing ? 'PUT' : 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ name, description }) })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to save learning outcome.')
      }
      setName(''); setDescription(''); setEditing(undefined); setFormOpen(false); await load()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save learning outcome.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    <Typography variant="h6">Learning outcomes</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>Name</TableCell><TableCell>Description</TableCell><TableCell>Action</TableCell></TableRow></TableHead>
      <TableBody>{outcomes.map(outcome => <TableRow key={outcome.id}><TableCell>{outcome.loName}</TableCell><TableCell>{outcome.description}</TableCell><TableCell><Button onClick={() => { setEditing(outcome); setName(outcome.loName); setDescription(outcome.description); setFormOpen(true) }}>Edit</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>
    {!formOpen && <div><Button variant="contained" onClick={() => { setEditing(undefined); setName(''); setDescription(''); setFormOpen(true) }}>Add learning outcome</Button></div>}
    {formOpen && <Stack component="form" spacing={2} onSubmit={save}>
      <TextField label="Name" required value={name} onChange={e => setName(e.target.value)} slotProps={{ htmlInput: { maxLength: 50 } }} />
      <TextField label="Description" required value={description} onChange={e => setDescription(e.target.value)} slotProps={{ htmlInput: { maxLength: 255 } }} />
      <Button type="submit" variant="contained" disabled={busy}>{editing ? 'Save learning outcome' : 'Add learning outcome'}</Button>
      <Button type="button" disabled={busy} onClick={() => { setEditing(undefined); setName(''); setDescription(''); setFormOpen(false) }}>Cancel</Button>
    </Stack>}
    <Button type="button" onClick={onClose}>Close learning outcomes</Button>
  </Stack>
}
