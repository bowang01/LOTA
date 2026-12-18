import { useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Group, Loader, Paper, PasswordInput, Select, Stack, Table, Text, TextInput, Title } from '@mantine/core'
import { CourseDialog, Icon, Pages, Search } from './CourseControls'
import { matches, useRecords, write } from './courseApi'

type College = { id: string; code: string; name: string; isActive: boolean; activeAdminCount: number }
type Administrator = { collegeId: string; userId: string; email: string; firstName: string; lastName: string; isActive: boolean; mustChangePassword: boolean }
type Dialog = { mode: 'add' } | { mode: 'edit' | 'status'; college: College }
  | { mode: 'assign' | 'create'; college?: College } | { mode: 'remove'; college: College; admin: Administrator }
type Props = { section: string; today: string; navigate: (id: string) => void }
const base = '/api/school/colleges'
const green = '#198754'
const label = (c: College) => c.name + ' (' + c.code + ')'
const options = (items: College[]) => items.map(c => ({ value: c.id, label: label(c) }))
const collegeUrl = (c: College) => base + '/' + encodeURIComponent(c.id)

export default function SchoolWorkspace({ section, today, navigate }: Props) {
  const [revision, refresh] = useState(0)
  const [notice, setNotice] = useState('')
  const [dialog, setDialog] = useState<Dialog>()
  const [query, setQuery] = useState('')
  const [filter, setFilter] = useState<string | null>(null)
  const [selected, setSelected] = useState(() => new URLSearchParams(location.search).get('college'))
  const [page, setPage] = useState(1)
  const directory = section === 'college-admins'
  const colleges = useRecords<College>(base, revision)
  const admins = useRecords<Administrator>(directory ? '/api/school/administrators' : '', revision)
  const current = colleges.data.find(c => c.id === selected)
  const active = colleges.data.filter(c => c.isActive)
  const missing = active.filter(c => !c.activeAdminCount)
  const loading = colleges.loading || admins.loading
  const error = colleges.error || admins.error
  const canAssign = !loading && !error && (selected ? !!current?.isActive : !!active.length)
  function open(d: Dialog) { setNotice(''); setDialog(d) }
  function retry() { refresh(n => n + 1) }
  function choose(id: string | null) {
    setPage(1)
    setSelected(id)
    history.replaceState(null, '', '/college-admins' + (id ? '?college=' + encodeURIComponent(id) : ''))
  }
  function showAdmins(c: College) {
    navigate('college-admins')
    history.replaceState(null, '', '/college-admins?college=' + encodeURIComponent(c.id))
  }
  function saved(message: string) {
    setDialog(undefined)
    setNotice(message)
    setQuery('')
    setFilter(null)
    setPage(1)
    retry()
  }
  const collegeRows = colleges.data.filter(c => matches(label(c), query) &&
    (!filter || (filter === 'missing' ? c.isActive && !c.activeAdminCount : c.isActive === (filter === 'active'))))
  const byId = new Map(colleges.data.map(c => [c.id, c]))
  const adminRows = admins.data.filter(a => {
    const c = byId.get(a.collegeId)
    return c && (!selected || selected === c.id) && matches([a.firstName, a.lastName, a.email, label(c)].join(' '), query)
  })
  const count = directory ? adminRows.length : collegeRows.length
  const start = (page - 1) * 10
  const stats = [
    { title: 'Total Colleges', value: colleges.data.length, icon: 'university', color: 'blue' },
    { title: 'Active Colleges', value: active.length, icon: 'check-circle', color: 'green' },
    { title: 'Active Admin Assignments', value: active.reduce((n,c) => n + c.activeAdminCount, 0), icon: 'user-shield', color: 'orange' },
  ]
  const actions = [
    { name: 'Manage Colleges', icon: 'university', color: 'blue', text: 'Edit college details and access', click: () => navigate('colleges') },
    { name: 'Add College', icon: 'plus-circle', color: 'green', text: 'Register a college and its code', click: () => open({ mode: 'add' }), disabled: loading || !!error },
    { name: 'College Administrators', icon: 'user-shield', color: 'indigo', text: 'Review assignments across colleges', click: () => navigate('college-admins') },
    { name: 'Assign Administrator', icon: 'user-plus', color: 'orange', text: 'Give an existing account college access', click: () => open({ mode: 'assign' }), disabled: !active.length },
  ]
  const feedback = <>
    {notice && <Alert color="green" withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    {error && <Alert color="red">{error} <Button variant="subtle" color="red" onClick={retry}>Retry</Button></Alert>}
  </>
  return <>
    {section === 'dashboard' ? <div className="dashboard">
      <div className="welcome-banner"><h1>Welcome to LOTA SuperAdmin Portal!</h1><p>Today is {today}</p></div>
      {feedback}
      <div className="dashboard-stats">{stats.map(s => <Paper key={s.title} shadow="sm" radius="md" className={'dashboard-stat stat-' + s.color}>
        <span className="dashboard-stat-icon"><Icon name={s.icon} /></span>
        <div><h2>{s.title}</h2><strong>{loading ? <Loader size="sm" /> : error ? '—' : s.value}</strong></div>
      </Paper>)}</div>
      <small className="dashboard-stat-note">Each active administrator counts once per active college they manage.</small>
      <Paper shadow="sm" radius="md" className="dashboard-panel">
        <h2><Icon name="bolt" /> &nbsp; Quick Actions</h2>
        <div className="dashboard-actions">{actions.map(a => <button key={a.name} type="button" disabled={a.disabled}
          className={'dashboard-action action-' + a.color} onClick={a.click}>
          <span className="dashboard-action-icon"><Icon name={a.icon} /></span>
          <strong>{a.name}</strong><small>{a.text}</small>
        </button>)}</div>
      </Paper>
      {!loading && !error && <Paper shadow="sm" radius="md" p="lg">
        <Group justify="space-between" mb="sm">
          <Title order={3} fz={20}><Icon name="user-shield" /> Administrator Coverage</Title>
          <ActionIcon variant="subtle" aria-label="Refresh dashboard" title="Refresh dashboard" onClick={retry}><Icon name="sync-alt" /></ActionIcon>
        </Group>
        {!active.length ? <Text c="dimmed">Create or enable a college to start assigning administrators.</Text>
          : !missing.length ? <Text c="green"><Icon name="check-circle" /> All active colleges have an active administrator.</Text>
          : <Stack gap="sm">
            <Text c="dimmed">These active colleges have no active administrator.</Text>
            {missing.map(c => <Group key={c.id} justify="space-between">
              <Text fw={600}>{label(c)}</Text>
              <Button size="xs" variant="outline" color={green} onClick={() => showAdmins(c)}>Manage Administrators</Button>
            </Group>)}
          </Stack>}
      </Paper>}
    </div> : <Stack gap="lg">
      <Group justify="space-between">
        <Title order={2} fz={32}>{directory ? 'College Administrators' : 'Manage Colleges'}</Title>
        {directory ? <Group gap="xs">
          <Button variant="outline" color={green} disabled={!canAssign} leftSection={<Icon name="user-plus" />} onClick={() => open({ mode: 'assign', college: current })}>Assign Existing Account</Button>
          <Button color={green} disabled={!canAssign} leftSection={<Icon name="plus" />} onClick={() => open({ mode: 'create', college: current })}>Create Administrator</Button>
        </Group> : <Button color={green} disabled={loading || !!error} leftSection={<Icon name="plus" />} onClick={() => open({ mode: 'add' })}>Add College</Button>}
      </Group>
      {feedback}
      {directory && !loading && !error && (!active.length || (selected && !current?.isActive)) &&
        <Alert color="orange">Select an active college to assign administrators. You can enable colleges in Manage Colleges.</Alert>}
      <Paper radius="md" shadow="sm">
        <Group p="md" justify="space-between">
          <Group gap="xs"><Title order={3} fz={20}><Icon name={directory ? 'user-shield' : 'university'} /> {directory ? 'Administrator List' : 'College List'}</Title>
            <Badge color="#0d6efd">{count}</Badge></Group>
          <Group gap="sm">
            <Search value={query} change={q => { setQuery(q); setPage(1) }} placeholder={directory ? 'Name, email or college...' : 'College name or code...'} />
            {directory ? <Select searchable clearable aria-label="Filter by college" placeholder="All colleges"
              data={options(colleges.data)} value={selected} onChange={choose} nothingFoundMessage="No matching colleges" />
              : <Select clearable aria-label="Filter by status" placeholder="All statuses" value={filter} onChange={v => { setFilter(v); setPage(1) }}
                data={[{ value: 'active', label: 'Active' }, { value: 'inactive', label: 'Inactive' }, { value: 'missing', label: 'No active administrator' }]} />}
          </Group>
        </Group>
        {loading ? <Loader m="lg" /> : !error && <>
          <div style={{ overflowX: 'auto' }}>
            <Table highlightOnHover verticalSpacing="sm" horizontalSpacing="md" miw={680}>
              <Table.Thead bg="#f8f9fa"><Table.Tr>
                {(directory ? ['Administrator','Email','College','Status','Actions'] : ['College','Code','Status','Active Admins','Actions'])
                  .map(h => <Table.Th key={h}>{h}</Table.Th>)}
              </Table.Tr></Table.Thead>
              <Table.Tbody>
                {!count && <Table.Tr><Table.Td colSpan={5} ta="center" c="dimmed" py="xl">
                  {query || filter ? 'No matching records.' : directory ? 'No administrator assignments found.' : 'No colleges yet. Use Add College to get started.'}
                </Table.Td></Table.Tr>}
                {directory ? adminRows.slice(start, start + 10).map(a => {
                  const c = byId.get(a.collegeId)!
                  return <Table.Tr key={c.id + '/' + a.userId}>
                    <Table.Td fw={600}>{a.firstName} {a.lastName}</Table.Td><Table.Td>{a.email}</Table.Td><Table.Td>{label(c)}</Table.Td>
                    <Table.Td><Badge tt="none" color={!c.isActive || !a.isActive ? 'gray' : a.mustChangePassword ? 'orange' : green}>
                      {!c.isActive ? 'College disabled' : !a.isActive ? 'Inactive account' : a.mustChangePassword ? 'Password change required' : 'Active'}
                    </Badge></Table.Td>
                    <Table.Td><Button color="red" variant="light" size="compact-sm" onClick={() => open({ mode: 'remove', college: c, admin: a })}>Remove Role</Button></Table.Td>
                  </Table.Tr>
                }) : collegeRows.slice(start, start + 10).map(c => <Table.Tr key={c.id}>
                  <Table.Td fw={600}>{c.name}</Table.Td><Table.Td><Badge variant="light">{c.code}</Badge></Table.Td>
                  <Table.Td><Badge tt="none" color={c.isActive ? green : 'gray'}>{c.isActive ? 'Active' : 'Inactive'}</Badge></Table.Td>
                  <Table.Td><Button variant="subtle" size="compact-sm" color={!c.activeAdminCount && c.isActive ? 'orange' : 'blue'} onClick={() => showAdmins(c)}>
                    {c.activeAdminCount} · Manage
                  </Button></Table.Td>
                  <Table.Td><Group gap="xs" wrap="nowrap">
                    <ActionIcon color={green} title="Edit College" aria-label={'Edit ' + c.name} onClick={() => open({ mode: 'edit', college: c })}><Icon name="edit" /></ActionIcon>
                    <Button variant="light" size="compact-sm" color={c.isActive ? 'red' : green} onClick={() => open({ mode: 'status', college: c })}>{c.isActive ? 'Disable' : 'Enable'}</Button>
                  </Group></Table.Td>
                </Table.Tr>)}
              </Table.Tbody>
            </Table>
          </div>
          <Pages count={count} page={page} change={setPage} />
        </>}
      </Paper>
    </Stack>}
    {dialog && <SchoolDialog dialog={dialog} colleges={colleges.data} close={() => setDialog(undefined)} saved={saved} />}
  </>
}

type DialogProps = { dialog: Dialog; colleges: College[]; close: () => void; saved: (message: string) => void }

function SchoolDialog({ dialog, colleges, close, saved }: DialogProps) {
  const initial = 'college' in dialog ? dialog.college : undefined
  const [name, setName] = useState(initial?.name ?? '')
  const [code, setCode] = useState(initial?.code ?? '')
  const [id, select] = useState<string | null>(initial?.id ?? null)
  const [firstName, setFirst] = useState('')
  const [lastName, setLast] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const college = colleges.find(c => c.id === id)
  if (dialog.mode === 'status') {
    const c = dialog.college
    const action = c.isActive ? 'Disable' : 'Enable'
    return <CourseDialog title={action + ' College'} action={action} close={close} submit={async () => {
      await write(collegeUrl(c) + '/status', 'PUT', { isActive: !c.isActive })
      saved(label(c) + (c.isActive ? ' disabled.' : ' enabled.'))
    }}>
      <Text>{action} <strong>{label(c)}</strong>?</Text>
      <Alert color={c.isActive ? 'orange' : 'blue'}>{c.isActive
        ? 'All members will lose access to this college. Their accounts, roles and course records will be retained.'
        : 'Active members will regain access according to their existing roles.'}</Alert>
    </CourseDialog>
  }
  if (dialog.mode === 'remove') {
    const { college: c, admin } = dialog
    return <CourseDialog title="Remove Administrator Role" action="Remove" close={close} submit={async () => {
      await write(collegeUrl(c) + '/administrators/' + encodeURIComponent(admin.userId), 'DELETE')
      saved('Removed ' + admin.email + ' from the administrators of ' + label(c) + '.')
    }}>
      <Text>Remove the Admin role for <strong>{admin.email}</strong> at <strong>{label(c)}</strong>?</Text>
      <Text size="sm">This keeps the account, other roles and other college memberships.</Text>
      {admin.isActive && c.activeAdminCount === 1 && <Alert color="orange">This will leave the college without an active administrator.</Alert>}
    </CourseDialog>
  }
  if (dialog.mode === 'add' || dialog.mode === 'edit') {
    const editing = dialog.mode === 'edit'
    return <CourseDialog title={editing ? 'Edit College' : 'Add College'} action={editing ? 'Save Changes' : 'Create College'}
      close={close} disabled={!name.trim() || !code.trim()} submit={async () => {
        await write(dialog.mode === 'edit' ? collegeUrl(dialog.college) : base, editing ? 'PUT' : 'POST',
          { name: name.trim(), code: code.trim().toUpperCase() })
        saved(name.trim() + (editing ? ' updated.' : ' created. Assign an administrator to give the college management access.'))
      }}>
      <TextInput required label="College Name" maxLength={100} value={name} onChange={e => setName(e.currentTarget.value)} />
      <TextInput required label="College Code" maxLength={50} pattern="[a-zA-Z0-9_\-]+" description="Use letters, numbers, hyphens or underscores. Codes are saved in uppercase."
        value={code} onChange={e => setCode(e.currentTarget.value)} />
      {!editing && colleges.length === 1 && <Alert color="orange">Adding a second college disables legacy business pages. The new college workspaces remain available.</Alert>}
    </CourseDialog>
  }
  const creating = dialog.mode === 'create'
  return <CourseDialog title={creating ? 'Create College Administrator' : 'Assign Existing Account'}
    action={creating ? 'Create Administrator' : 'Assign Administrator'} close={close}
    disabled={!college?.isActive || !email.trim() || (creating && (!firstName.trim() || !lastName.trim() || !password))}
    submit={async () => {
      if (!college?.isActive) throw new Error('Select an active college.')
      const path = collegeUrl(college) + '/administrators'
      await write(creating ? path + '/new' : path, 'POST', creating
        ? { firstName: firstName.trim(), lastName: lastName.trim(), email: email.trim(), temporaryPassword: password }
        : { email: email.trim() })
      saved(email.trim() + ' is now an administrator of ' + label(college) + '.')
    }}>
    {initial ? <Text fw={600}>{label(initial)}</Text> : <Select required searchable label="College" placeholder="Select a college"
      value={id} onChange={select} data={options(colleges.filter(c => c.isActive))} />}
    {creating ? <>
      <TextInput label="First Name" required maxLength={50} value={firstName} onChange={e => setFirst(e.currentTarget.value)} />
      <TextInput label="Last Name" required maxLength={50} value={lastName} onChange={e => setLast(e.currentTarget.value)} />
    </> : <Text size="sm">Enter the email of an existing active account. This grants Admin access only in the selected college.</Text>}
    <TextInput required label="Email" type="email" maxLength={256} value={email} onChange={e => setEmail(e.currentTarget.value)} />
    {creating && <PasswordInput required label="Temporary Password" autoComplete="new-password" minLength={6}
      description="Use uppercase and lowercase letters, a number and a symbol. The administrator must change this password at first sign-in."
      value={password} onChange={e => setPassword(e.currentTarget.value)} />}
  </CourseDialog>
}
