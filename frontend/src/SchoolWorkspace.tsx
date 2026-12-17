import { useEffect, useState, type FormEvent } from 'react'
import { Modal } from '@mantine/core'
import { Alert, Button, FormControl, InputLabel, MenuItem, Paper, Select, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from './ui'

type College = { id: string; code: string; name: string; isActive: boolean }
type Administrator = { userId: string; email: string; firstName: string; lastName: string; isActive: boolean }

async function submit(path: string, data?: object, method = 'POST') {
  const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrf.ok) throw new Error('Unable to obtain a security token.')
  const { token } = await csrf.json() as { token: string }
  const response = await fetch(path, { method, credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: data ? JSON.stringify(data) : undefined })
  if (!response.ok) {
    const error = await response.json().catch(() => null) as { message?: string } | null
    throw new Error(error?.message ?? 'Unable to complete the request.')
  }
}

export default function SchoolWorkspace() {
  const [colleges, setColleges] = useState<College[]>([])
  const [name, setName] = useState('')
  const [code, setCode] = useState('')
  const [email, setEmail] = useState('')
  const [selected, setSelected] = useState('')
  const [administrators, setAdministrators] = useState<Administrator[]>([])
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [newEmail, setNewEmail] = useState('')
  const [temporaryPassword, setTemporaryPassword] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)
  const [form, setForm] = useState<'college' | 'assign' | 'administrator'>()
  async function load() {
    const response = await fetch('/api/school/colleges', { credentials: 'same-origin', cache: 'no-store' })
    if (!response.ok) throw new Error('Unable to load colleges.')
    setColleges(await response.json() as College[])
  }
  useEffect(() => {
    const abort = new AbortController()
    fetch('/api/school/colleges', { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async response => { if (!response.ok) throw new Error('Unable to load colleges.'); return await response.json() as College[] })
      .then(setColleges).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [])
  async function loadAdministrators(collegeId: string) {
    const response = await fetch(`/api/school/colleges/${encodeURIComponent(collegeId)}/administrators`, { credentials: 'same-origin', cache: 'no-store' })
    if (!response.ok) throw new Error('Unable to load college administrators.')
    setAdministrators(await response.json() as Administrator[])
  }
  useEffect(() => {
    if (!selected) return
    const abort = new AbortController()
    fetch(`/api/school/colleges/${encodeURIComponent(selected)}/administrators`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async response => { if (!response.ok) throw new Error('Unable to load college administrators.'); return await response.json() as Administrator[] })
      .then(setAdministrators).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [selected])
  async function create(event: FormEvent) {
    event.preventDefault(); setError(''); setNotice(''); setBusy(true)
    try { await submit('/api/school/colleges', { name, code }); setName(''); setCode(''); await load(); setForm(undefined); setNotice('College created.') }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to create college.') }
    finally { setBusy(false) }
  }
  async function assign(event: FormEvent) {
    event.preventDefault(); setError(''); setNotice(''); setBusy(true)
    try { await submit(`/api/school/colleges/${encodeURIComponent(selected)}/administrators`, { email }); setEmail(''); await loadAdministrators(selected); setForm(undefined); setNotice('College administrator assigned.') }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to assign administrator.') }
    finally { setBusy(false) }
  }
  async function createAdmin(event: FormEvent) {
    event.preventDefault(); setError(''); setNotice(''); setBusy(true)
    try {
      await submit(`/api/school/colleges/${encodeURIComponent(selected)}/administrators/new`, { firstName, lastName, email: newEmail, temporaryPassword })
      setFirstName(''); setLastName(''); setNewEmail(''); setTemporaryPassword(''); await loadAdministrators(selected); setForm(undefined); setNotice('College administrator created.')
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to create administrator.') }
    finally { setBusy(false) }
  }
  async function removeAdmin(userId: string) {
    setError(''); setNotice(''); setBusy(true)
    try { await submit(`/api/school/colleges/${encodeURIComponent(selected)}/administrators/${encodeURIComponent(userId)}`, undefined, 'DELETE'); await loadAdministrators(selected); setNotice('College administrator role removed.') }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to remove administrator.') }
    finally { setBusy(false) }
  }
  async function setCollegeStatus(college: College) {
    setError(''); setNotice(''); setBusy(true)
    try { await submit(`/api/school/colleges/${encodeURIComponent(college.id)}/status`, { isActive: !college.isActive }, 'PUT'); await load(); if (selected === college.id) { setSelected(''); setAdministrators([]) }; setNotice(`College ${college.isActive ? 'disabled' : 'enabled'}.`) }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to update college status.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    <Typography variant="h5" component="h2">School administration</Typography>
    <Alert severity="warning">Creating a second college disables legacy business pages. The new college workspaces remain available.</Alert>
    {error && <Alert severity="error">{error}</Alert>}{notice && <Alert severity="success">{notice}</Alert>}
    <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>College</TableCell><TableCell>Code</TableCell><TableCell>Status</TableCell><TableCell>Action</TableCell></TableRow></TableHead>
      <TableBody>{colleges.map(c => <TableRow key={c.id}><TableCell>{c.name}</TableCell><TableCell>{c.code}</TableCell><TableCell>{c.isActive ? 'Active' : 'Inactive'}</TableCell><TableCell><Button disabled={busy} onClick={() => setCollegeStatus(c)}>{c.isActive ? 'Disable' : 'Enable'}</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>
    <div><Button variant="contained" onClick={() => setForm('college')}>Create college</Button></div>
    <Modal opened={form === 'college'} onClose={() => setForm(undefined)} title="Create college" centered>
    {error && <Alert severity="error">{error}</Alert>}
    <Stack component="form" spacing={2} onSubmit={create}>
      <TextField label="College name" required value={name} onChange={e => setName(e.target.value)} />
      <TextField label="Code" required value={code} onChange={e => setCode(e.target.value)} helperText="Letters, numbers, hyphens and underscores only." />
      <Button type="submit" variant="contained" disabled={busy}>Create college</Button>
    </Stack></Modal>
    <Typography variant="h6">College administrators</Typography>
    <FormControl><InputLabel id="assign-college">College</InputLabel><Select labelId="assign-college" label="College" value={selected} onChange={e => { setAdministrators([]); setSelected(e.target.value) }}>{colleges.filter(c => c.isActive).map(c => <MenuItem key={c.id} value={c.id}>{c.name} ({c.code})</MenuItem>)}</Select></FormControl>
    <Stack direction="row" spacing={1}><Button variant="outlined" disabled={!selected} onClick={() => setForm('assign')}>Assign existing administrator</Button><Button variant="contained" disabled={!selected} onClick={() => setForm('administrator')}>Create college administrator</Button></Stack>
    <Modal opened={form === 'assign'} onClose={() => setForm(undefined)} title="Assign college administrator" centered>
    {error && <Alert severity="error">{error}</Alert>}
    <Typography variant="body2">The account must already exist and be active.</Typography>
    <Stack component="form" spacing={2} onSubmit={assign}>
      <TextField label="Account email" type="email" required value={email} onChange={e => setEmail(e.target.value)} />
      <Button type="submit" variant="outlined" disabled={busy || !selected}>Assign administrator</Button>
    </Stack></Modal>
    {selected && <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>Administrator</TableCell><TableCell>Email</TableCell><TableCell>Status</TableCell><TableCell>Action</TableCell></TableRow></TableHead>
      <TableBody>{administrators.map(admin => <TableRow key={admin.userId}><TableCell>{admin.firstName} {admin.lastName}</TableCell><TableCell>{admin.email}</TableCell><TableCell>{admin.isActive ? 'Active' : 'Inactive'}</TableCell><TableCell><Button disabled={busy} onClick={() => removeAdmin(admin.userId)}>Remove role</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>}
    <Modal opened={form === 'administrator'} onClose={() => { setForm(undefined); setTemporaryPassword('') }} title="Create college administrator" centered>
    {error && <Alert severity="error">{error}</Alert>}
    <Typography variant="body2">Uses the selected college. The account must change its temporary password at first sign-in.</Typography>
    <Stack component="form" spacing={2} onSubmit={createAdmin}>
      <TextField label="First name" required value={firstName} onChange={e => setFirstName(e.target.value)} />
      <TextField label="Last name" required value={lastName} onChange={e => setLastName(e.target.value)} />
      <TextField label="Email" type="email" required value={newEmail} onChange={e => setNewEmail(e.target.value)} />
      <TextField label="Temporary password" type="password" required autoComplete="new-password" value={temporaryPassword} onChange={e => setTemporaryPassword(e.target.value)} />
      <Button type="submit" variant="contained" disabled={busy || !selected}>Create college administrator</Button>
    </Stack></Modal>
  </Stack>
}
