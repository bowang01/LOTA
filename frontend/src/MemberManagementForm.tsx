import { useState, type FormEvent } from 'react'
import { Alert, Button, Stack, TextField, Typography } from './ui'

export default function MemberManagementForm({ collegeId, role, onSaved }: { collegeId: string; role: 'Student' | 'Tutor'; onSaved: () => void }) {
  const [email, setEmail] = useState(''); const [firstName, setFirstName] = useState(''); const [lastName, setLastName] = useState('')
  const [password, setPassword] = useState(''); const [creating, setCreating] = useState(false)
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  async function submit(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`/api/colleges/${encodeURIComponent(collegeId)}/workspace/members${creating ? '/new' : ''}`, {
        method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify(creating ? { email, firstName, lastName, temporaryPassword: password, role } : { email, role }),
      })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to save member.')
      }
      setEmail(''); setFirstName(''); setLastName(''); setPassword(''); onSaved()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save member.') }
    finally { setBusy(false) }
  }
  return <Stack component="form" spacing={2} onSubmit={submit}>
    <Typography variant="h6">{creating ? `Create ${role.toLowerCase()} account` : `Assign existing ${role.toLowerCase()}`}</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <TextField label="Email" type="email" required value={email} onChange={e => setEmail(e.target.value)} />
    {creating && <>
      <TextField label="First name" required value={firstName} onChange={e => setFirstName(e.target.value)} />
      <TextField label="Last name" required value={lastName} onChange={e => setLastName(e.target.value)} />
      <TextField label="Temporary password" type="password" autoComplete="new-password" required value={password} onChange={e => setPassword(e.target.value)} helperText="The user must change this password at first sign-in." />
    </>}
    <Button type="submit" variant="contained" disabled={busy}>{creating ? 'Create account' : 'Assign account'}</Button>
    <Button type="button" onClick={() => { setCreating(!creating); setError(''); setPassword('') }} disabled={busy}>{creating ? 'Assign an existing account' : 'Create a new account'}</Button>
  </Stack>
}
