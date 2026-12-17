import { useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, FormControl, InputLabel, MenuItem, Select, Stack, TextField, Typography } from './ui'

type QualificationType = { id: string; qualificationTypeName: string }
export type QualificationToEdit = { id: string; qualificationName: string; qualificationTypeId: string | null; level: number }

async function submit(path: string, method: 'POST' | 'PUT', body: object) {
  const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrf.ok) throw new Error('Unable to obtain a security token.')
  const { token } = await csrf.json() as { token: string }
  const response = await fetch(path, { method, credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify(body) })
  if (!response.ok) {
    const error = await response.json().catch(() => null) as { message?: string } | null
    throw new Error(error?.message ?? 'Unable to save qualification.')
  }
}

export default function QualificationForm({ collegeId, editing, onCancel, onSaved }: { collegeId: string; editing?: QualificationToEdit; onCancel: () => void; onSaved: () => void }) {
  const [types, setTypes] = useState<QualificationType[]>([])
  const [name, setName] = useState(editing?.qualificationName ?? '')
  const [typeId, setTypeId] = useState(editing?.qualificationTypeId ?? '')
  const [level, setLevel] = useState(String(editing?.level ?? ''))
  const [typeName, setTypeName] = useState('')
  const [typeFormOpen, setTypeFormOpen] = useState(false)
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const base = `/api/colleges/${encodeURIComponent(collegeId)}/workspace`
  async function loadTypes() {
    const response = await fetch(`${base}/qualification-types`, { credentials: 'same-origin', cache: 'no-store' })
    if (!response.ok) throw new Error('Unable to load qualification types.')
    setTypes(await response.json() as QualificationType[])
  }
  useEffect(() => {
    const abort = new AbortController()
    fetch(`${base}/qualification-types`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async response => { if (!response.ok) throw new Error('Unable to load qualification types.'); return await response.json() as QualificationType[] })
      .then(setTypes).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base])
  async function save(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      await submit(`${base}/qualifications${editing ? `/${encodeURIComponent(editing.id)}` : ''}`, editing ? 'PUT' : 'POST', { name, typeId, level: Number(level) })
      setName(''); setTypeId(''); setLevel(''); onSaved()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save qualification.') }
    finally { setBusy(false) }
  }
  async function createType(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try { await submit(`${base}/qualification-types`, 'POST', { name: typeName }); setTypeName(''); setTypeFormOpen(false); await loadTypes() }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to create type.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    {error && <Alert severity="error">{error}</Alert>}
    <Typography variant="h6">{editing ? 'Edit qualification' : 'Create qualification'}</Typography>
    <Stack component="form" spacing={2} onSubmit={save}>
      <TextField label="Name" required value={name} onChange={e => setName(e.target.value)} slotProps={{ htmlInput: { maxLength: 50 } }} />
      <FormControl required><InputLabel id="qualification-type">Type</InputLabel><Select labelId="qualification-type" label="Type" value={typeId} onChange={e => setTypeId(e.target.value)}>{types.map(t => <MenuItem key={t.id} value={t.id}>{t.qualificationTypeName}</MenuItem>)}</Select></FormControl>
      <TextField label="Level" type="number" required value={level} onChange={e => setLevel(e.target.value)} slotProps={{ htmlInput: { step: 1 } }} />
      <Button type="submit" variant="contained" disabled={busy || !typeId}>{editing ? 'Save qualification' : 'Create qualification'}</Button>
      {editing && <Button type="button" disabled={busy} onClick={onCancel}>Cancel editing</Button>}
    </Stack>
    {!typeFormOpen && <div><Button type="button" variant="outlined" onClick={() => setTypeFormOpen(true)}>Create qualification type</Button></div>}
    {typeFormOpen && <Stack component="form" spacing={2} onSubmit={createType}>
      <TextField label="Type name" required value={typeName} onChange={e => setTypeName(e.target.value)} slotProps={{ htmlInput: { maxLength: 50 } }} />
      <Button type="submit" variant="outlined" disabled={busy}>Create type</Button>
      <Button type="button" disabled={busy} onClick={() => { setTypeName(''); setTypeFormOpen(false) }}>Cancel</Button>
    </Stack>}
  </Stack>
}
