import { useState, type FormEvent } from 'react'
import { Alert, Button, Stack, TextField, Typography } from './ui'

export type TrimesterToEdit = { id: string; academicYear: number; trimesterNumber: number }
export default function TrimesterForm({ collegeId, editing, onCancel, onSaved }: { collegeId: string; editing?: TrimesterToEdit; onCancel: () => void; onSaved: () => void }) {
  const [year, setYear] = useState(String(editing?.academicYear ?? ''))
  const [number, setNumber] = useState(String(editing?.trimesterNumber ?? ''))
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  async function save(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const path = `/api/colleges/${encodeURIComponent(collegeId)}/workspace/trimesters${editing ? `/${encodeURIComponent(editing.id)}` : ''}`
      const response = await fetch(path, { method: editing ? 'PUT' : 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ academicYear: Number(year), trimesterNumber: Number(number) }) })
      if (!response.ok) {
        const error = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(error?.message ?? 'Unable to save trimester.')
      }
      setYear(''); setNumber(''); onSaved()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save trimester.') }
    finally { setBusy(false) }
  }
  return <Stack component="form" spacing={2} onSubmit={save}>
    <Typography variant="h6">{editing ? 'Edit trimester' : 'Create trimester'}</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <TextField label="Academic year" type="number" required value={year} onChange={e => setYear(e.target.value)} slotProps={{ htmlInput: { min: 1900, max: 9999, step: 1 } }} />
    <TextField label="Trimester number" type="number" required value={number} onChange={e => setNumber(e.target.value)} slotProps={{ htmlInput: { min: 1, max: 3, step: 1 } }} />
    <Button type="submit" variant="contained" disabled={busy}>{editing ? 'Save trimester' : 'Create trimester'}</Button>
    {editing && <Button type="button" disabled={busy} onClick={onCancel}>Cancel editing</Button>}
  </Stack>
}
