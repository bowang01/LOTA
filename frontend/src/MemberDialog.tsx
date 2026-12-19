import { apiFetch, apiUrl } from './api'
import { useState, type FormEvent } from 'react'
import { Alert, Button, FileInput, Group, Modal, PasswordInput, SegmentedControl, SimpleGrid, Stack, Text, TextInput } from '@mantine/core'

export type MemberRole = 'Student' | 'Tutor'
export type Member = { id: string; firstName: string; lastName: string; studentNo?: string | null; email: string; isActive: boolean; canEdit: boolean }
export type Dialog = { mode: 'add' | 'upload' } | { mode: 'edit'; row: Member } | { mode: 'delete'; rows: Member[] }
type Report = { created: number; errors: string[]; warnings: string[] }
type Props = { base: string; role: MemberRole; collegeName: string; dialog: Dialog; onClose: () => void; onSaved: (message: string) => void }

async function send(url: string, method: string, data: object) {
  const csrf = await apiFetch('/api/auth/csrf', { cache: 'no-store' })
  if (!csrf.ok) throw new Error('Unable to obtain a security token.')
  const { token } = await csrf.json()
  const headers = new Headers({ 'X-CSRF-TOKEN': token })
  if (!(data instanceof FormData)) headers.set('Content-Type', 'application/json')
  const response = await apiFetch(url, { method, headers, body: data instanceof FormData ? data : JSON.stringify(data) })
  if (!response.ok) {
    const error = await response.json().catch(() => null)
    throw new Error(error?.message ?? 'Unable to complete the operation. Check the details and try again.')
  }
  return response
}

export default function MemberDialog({ base, role, collegeName, dialog, onClose, onSaved }: Props) {
  const student = role === 'Student'
  const resource = student ? 'students' : 'tutors'
  const path = base + '/' + resource
  const editing = dialog.mode === 'edit' ? dialog.row : undefined
  const removing = dialog.mode === 'delete' ? dialog.rows : undefined
  const upload = dialog.mode === 'upload'
  const locked = editing && !editing.canEdit
  const [account, setAccount] = useState('new')
  const existing = account === 'existing'
  const [firstName, setFirstName] = useState(editing?.firstName ?? '')
  const [lastName, setLastName] = useState(editing?.lastName ?? '')
  const [email, setEmail] = useState(editing?.email ?? '')
  const [studentNo, setStudentNo] = useState(editing?.studentNo ?? '')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [report, setReport] = useState<Report>()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const title = removing ? removing.length > 1 ? 'Delete Selected ' + role + 's' : 'Delete ' + role
    : upload ? 'Upload Excel' : editing ? 'Edit ' + role : 'Add ' + role
  const icon = removing ? 'trash' : upload ? 'file-excel' : editing ? 'user-edit' : 'user-plus'
  const action = removing ? 'Delete' : upload ? 'Upload' : editing ? 'Update' : existing ? 'Assign' : 'Add'

  function close() {
    if (busy) return
    if (report?.created) onSaved(`Imported ${report.created} ${resource}.`)
    else onClose()
  }

  async function save(event: FormEvent) {
    event.preventDefault()
    if (busy || report || locked) return
    setBusy(true)
    setError('')
    try {
      if (removing) {
        await send(path + '/remove', 'POST', { ids: removing.map(row => row.id) })
        onSaved(role + ' roles removed from ' + collegeName + '.')
      } else if (upload) {
        if (!file || file.size > 5_000_000 || !/\.xlsx?$/i.test(file.name)) throw new Error('Select an .xls or .xlsx file up to 5 MB.')
        const body = new FormData()
        body.append('file', file)
        const response = await send(path + '/import', 'POST', body)
        setReport(await response.json())
      } else if (existing) {
        await send(base + '/members', 'POST', { email: email.trim(), role, studentNo: student ? studentNo.trim() : undefined })
        onSaved(role + ' role assigned.')
      } else {
        if (password !== confirm) throw new Error('Passwords do not match.')
        if (!student && (!firstName.trim() || !lastName.trim())) throw new Error('Enter both names.')
        if (student && !editing && !studentNo.trim()) throw new Error('Enter a student ID.')
        const details = { firstName: firstName.trim(), lastName: lastName.trim(), email: email.trim() }
        if (editing) {
          await send(path + '/' + encodeURIComponent(editing.id), 'PUT', { ...details, password: password || null })
          onSaved(role + ' updated.')
        } else {
          await send(base + '/members/new', 'POST', { ...details, role, temporaryPassword: password, studentNo: student ? studentNo.trim() : undefined })
          onSaved(role + ' added.')
        }
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Unable to save changes.')
    } finally { setBusy(false) }
  }

  return <Modal opened centered size={upload || removing ? 500 : 800} onClose={close}
    styles={{ header: { background: removing ? '#dc3545' : '#198754', color: 'white' },
      title: { fontSize: 20 }, close: { color: 'white' }, body: { paddingTop: 18 } }}
    title={<><i aria-hidden="true" className={'fas fa-' + icon} /> {title}</>}>
    <form onSubmit={save}><Stack>
      {error && <Alert color="red">{error}</Alert>}
      {removing ? <>
        <Text>Remove the {role} role from {removing.length} {removing.length === 1 ? 'person' : 'people'} in {collegeName}?</Text>
        <Text size="sm" mah={150} style={{ overflowY: 'auto' }}>{removing.map(row => student && row.studentNo ? row.studentNo + ' · ' + row.email : row.email).join(', ')}</Text>
        <Alert color="orange">Accounts, other roles and other colleges are preserved. {student ? 'Remove active enrolments first. Grades are retained.' : 'Reassign active course offerings before removal.'}</Alert>
      </> : report ? <>
        <Text fw={600}>{report.created} imported · {report.errors.length} failed</Text>
        {report.warnings.map(w => <Alert key={w} color="orange">{w}</Alert>)}
        {report.errors.length > 0 && <Alert color="red">{report.errors.map(e => <div key={e}>{e}</div>)}</Alert>}
      </> : upload ? <>
        <FileInput label="Select Excel File" required accept=".xlsx,.xls" description=".xlsx or .xls · 5 MB maximum · up to 1,000 records" value={file} onChange={setFile} />
        <Alert color="blue" title="Excel File Format Requirements">
          {student ? 'StudentID and Email are required. FirstName and SurName are optional. Store IDs as text to keep leading zeros.' : 'Include Surname, FirstName and Email in the first row.'}
          {' '}New accounts receive a password setup link when email delivery is configured.
          For existing accounts, use Add {role} → Assign existing account.
        </Alert>
        <Button component="a" href={apiUrl(path + '/template')} download variant="outline" color="blue" w="fit-content"
          leftSection={<i aria-hidden="true" className="fas fa-download" />}>Download Template</Button>
      </> : <>
        {!editing && <SegmentedControl value={account} disabled={busy} onChange={value => { setAccount(value); setError('') }}
          data={[{ value: 'new', label: 'New account' }, { value: 'existing', label: 'Assign existing account' }]} />}
        {locked && <Alert color="blue">{editing.isActive ? 'This account is shared across colleges or roles.' : 'This account is inactive.'} Its name, email and password are read-only here.</Alert>}
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          {!existing && <>
            <TextInput label="FirstName" required={!student} disabled={locked} maxLength={50} value={firstName} onChange={e => setFirstName(e.currentTarget.value)} />
            <TextInput label="SurName" required={!student} disabled={locked} maxLength={50} value={lastName} onChange={e => setLastName(e.currentTarget.value)} />
          </>}
          <TextInput label="Email" type="email" required disabled={locked} maxLength={256} value={email} onChange={e => setEmail(e.currentTarget.value)} />
          {student && <TextInput label="Student ID" required={!editing} readOnly={!!editing} maxLength={255}
            value={studentNo} onChange={e => setStudentNo(e.currentTarget.value)} />}
          {!existing && !locked && <>
            <PasswordInput label={student && editing ? 'New Password' : 'Password'} required={!editing} autoComplete="new-password" placeholder={editing ? 'Leave blank to keep current password' : ''}
              value={password} onChange={e => setPassword(e.currentTarget.value)} />
            <PasswordInput label={student && editing ? 'Confirm New Password' : 'Confirm Password'} required={!editing || !!password} autoComplete="new-password"
              value={confirm} onChange={e => setConfirm(e.currentTarget.value)} />
          </>}
        </SimpleGrid>
        {!existing && !locked && <Text size="sm" c="dimmed">A new temporary password must be changed at the next sign-in.</Text>}
      </>}
      <Group justify="flex-end" mt="md">
        <Button color="#6c757d" type="button" data-autofocus={removing ? true : undefined} disabled={busy} onClick={close}>{report || locked ? 'Close' : 'Cancel'}</Button>
        {!report && !locked && <Button color={removing ? '#dc3545' : '#198754'} type="submit" loading={busy}
          leftSection={<i aria-hidden="true" className={'fas fa-' + (removing ? 'trash' : upload ? 'upload' : 'save')} />}>{action}</Button>}
      </Group>
    </Stack></form>
  </Modal>
}
