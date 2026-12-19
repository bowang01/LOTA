import { apiFetch } from './api'
import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Checkbox, Group, Loader, Pagination, Paper, Stack, Table, Text, TextInput, Title } from '@mantine/core'
import MemberDialog, { type Dialog, type Member, type MemberRole } from './MemberDialog'

const pageSize = 10
export default function MemberRoster({ collegeId, collegeName, role }: { collegeId: string; collegeName: string; role: MemberRole }) {
  const student = role === 'Student'
  const resource = student ? 'students' : 'tutors'
  const base = '/api/colleges/' + encodeURIComponent(collegeId) + '/workspace'
  const pageKey = resource + '.page.' + collegeId
  const [input, setInput] = useState(() => new URLSearchParams(location.search).get('searchTerm') ?? '')
  const [search, setSearch] = useState(input.trim())
  const [page, setPage] = useState(() => search ? 1 : Number(localStorage.getItem(pageKey)) || 1)
  const [rows, setRows] = useState<Member[]>()
  const [selected, setSelected] = useState<string[]>([])
  const [dialog, setDialog] = useState<Dialog>()
  const [notice, setNotice] = useState('')
  const [updated, setUpdated] = useState('')
  const [error, setError] = useState('')
  const [revision, setRevision] = useState(0)

  useEffect(() => {
    const abort = new AbortController()
    apiFetch(base + '/' + resource + '?includeInactive=true', { cache: 'no-store', signal: abort.signal })
      .then(response => {
        if (!response.ok) throw new Error('Unable to load ' + resource + '.')
        return response.json()
      })
      .then(data => { if (!abort.signal.aborted) setRows(data) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, resource, revision])

  function apply(value: string) {
    setSearch(value.trim())
    setPage(1)
    setSelected([])
  }
  useEffect(() => {
    if (dialog || input.trim() === search || input.trim().length === 1) return
    const timer = setTimeout(() => apply(input), 500)
    return () => clearTimeout(timer)
  }, [input, search, dialog])

  const query = search.toLowerCase()
  const matches = (rows ?? []).filter(r => [r.studentNo, r.firstName, r.lastName, r.email, r.firstName + ' ' + r.lastName, r.lastName + ' ' + r.firstName]
    .some(value => value?.toLowerCase().includes(query)))
  const pages = Math.max(1, Math.ceil(matches.length / pageSize))
  const current = Math.max(1, Math.min(page, pages))
  const start = (current - 1) * pageSize
  const visible = matches.slice(start, start + pageSize)
  const selectable = (student ? matches : visible).map(row => row.id)
  const selection = new Set(selected)
  const checked = selectable.filter(id => selection.has(id)).length
  const all = !!selectable.length && checked === selectable.length
  const selectAll = () => setSelected(ids => [...new Set([...ids, ...selectable])])

  useEffect(() => {
    // Consume legacy search links without retaining names or emails in the address bar.
    history.replaceState(null, '', '/' + resource)
  }, [resource])

  useEffect(() => {
    if (!updated || !rows) return
    const timer = setTimeout(() => setUpdated(''), 2000)
    return () => clearTimeout(timer)
  }, [updated, rows])

  useEffect(() => {
    if (rows && !search) localStorage.setItem(pageKey, String(current))
  }, [current, rows, search, pageKey])

  function refresh() {
    setRows(undefined)
    setSelected([])
    setError('')
    setRevision(value => value + 1)
  }

  return <Stack gap="lg">
    <Group justify="space-between">
      <Title order={2} fz={32}>Manage {role}s</Title>
      <Group gap="xs">
        <Button color="#198754" leftSection={<i aria-hidden="true" className="fas fa-plus" />} onClick={() => setDialog({ mode: 'add' })}>Add {role}</Button>
        <Button variant="outline" color="#198754" leftSection={<i aria-hidden="true" className="fas fa-file-excel" />} onClick={() => setDialog({ mode: 'upload' })}>Upload Excel</Button>
      </Group>
    </Group>
    {notice && <Alert withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    <Paper radius="sm" shadow="sm">
      <Group justify="space-between" p="md">
        <Group gap="xs">
          <i aria-hidden="true" className="fas fa-users" style={{ color: '#0d6efd', fontSize: 20 }} />
          <Title order={3} fz={20}>{role} List</Title>
          {rows && <Badge size="lg" radius="sm" color="#0d6efd">{matches.length}</Badge>}
          {search && <Badge radius="sm" tt="none" color="#0dcaf0" maw={200}>“{search}”</Badge>}
        </Group>
        <form onSubmit={e => { e.preventDefault(); apply(input) }}>
          <Group gap={0} wrap="nowrap">
            <TextInput aria-label={role + ' search'} placeholder={student ? 'ID, name or email...' : 'name or email...'} value={input} onChange={e => setInput(e.currentTarget.value)}
              leftSection={<i aria-hidden="true" className="fas fa-search" />} />
            <ActionIcon size={36} color="gray" variant="outline" type="submit" aria-label="Search" title="Search"><i className="fas fa-search" /></ActionIcon>
            {search && <ActionIcon size={36} color="red" variant="outline" type="button" aria-label="Clear Search" title="Clear Search"
              onClick={() => { setInput(''); apply('') }}><i className="fas fa-times" /></ActionIcon>}
          </Group>
        </form>
      </Group>
      {selected.length > 0 && <Group px="md" py="xs">
        <Button size="xs" variant="outline" color="blue" onClick={selectAll}>Select All</Button>
        <Button size="xs" variant="outline" color="gray" onClick={() => setSelected([])}>Deselect All</Button>
        <Button size="xs" color="#dc3545" leftSection={<i aria-hidden="true" className="fas fa-trash" />}
          onClick={() => setDialog({ mode: 'delete', rows: matches.filter(r => selection.has(r.id)) })}>Delete Selected ({selected.length})</Button>
      </Group>}
      {error ? <Alert color="red">{error} <Button variant="subtle" onClick={refresh}>Retry</Button></Alert> : <div style={{ overflowX: 'auto' }}>
        <Table highlightOnHover verticalSpacing={8} horizontalSpacing={8}>
          <Table.Thead bg="#f8f9fa"><Table.Tr>
            <Table.Th w={40}><Checkbox size="xs" aria-label={student ? 'Select all matching students' : 'Select all tutors on this page'} checked={all} disabled={!matches.length}
              indeterminate={checked > 0 && !all} onChange={() => all ? setSelected(ids => student ? [] : ids.filter(id => !selectable.includes(id))) : selectAll()} /></Table.Th>
            {student ? <><Table.Th>Student ID</Table.Th><Table.Th visibleFrom="sm">Surname</Table.Th><Table.Th visibleFrom="sm">FirstName</Table.Th></>
              : <><Table.Th>FirstName</Table.Th><Table.Th>SurName</Table.Th></>}
            <Table.Th visibleFrom="md">Email</Table.Th><Table.Th visibleFrom={student ? undefined : 'sm'}>Password</Table.Th>
            <Table.Th visibleFrom="sm">Status</Table.Th><Table.Th>Actions</Table.Th>
          </Table.Tr></Table.Thead>
          <Table.Tbody>
            {visible.map(row => <Table.Tr key={row.id} bg={updated === row.id ? '#d4edda' : undefined}>
              <Table.Td><Checkbox size="xs" aria-label={'Select ' + row.email} checked={selected.includes(row.id)}
                onChange={() => setSelected(ids => ids.includes(row.id) ? ids.filter(id => id !== row.id) : [...ids, row.id])} /></Table.Td>
              {student ? <>
                <Table.Td style={{ overflowWrap: 'anywhere' }}>{row.studentNo || 'N/A'}</Table.Td>
                <Table.Td visibleFrom="sm">{row.lastName || 'N/A'}</Table.Td><Table.Td visibleFrom="sm">{row.firstName || 'N/A'}</Table.Td>
              </> : <><Table.Td>{row.firstName || 'N/A'}</Table.Td><Table.Td>{row.lastName || 'N/A'}</Table.Td></>}
              <Table.Td visibleFrom="md" style={{ overflowWrap: 'anywhere' }}>{row.email}</Table.Td>
              <Table.Td visibleFrom={student ? undefined : 'sm'} c="dimmed">••••••••</Table.Td>
              <Table.Td visibleFrom="sm"><Badge color={row.isActive ? '#198754' : '#6c757d'} tt="none" radius="sm">{row.isActive ? 'Active' : 'Inactive'}</Badge></Table.Td>
              <Table.Td><ActionIcon.Group>
                <ActionIcon title="Edit" aria-label="Edit" color="#198754" onClick={() => setDialog({ mode: 'edit', row })}><i className="fas fa-edit" /></ActionIcon>
                <ActionIcon title="Delete" aria-label="Delete" color="#dc3545" onClick={() => setDialog({ mode: 'delete', rows: [row] })}><i className="fas fa-trash" /></ActionIcon>
              </ActionIcon.Group></Table.Td>
            </Table.Tr>)}
            {!matches.length && <Table.Tr><Table.Td colSpan={student ? 8 : 7} ta="center" py="xl" c="dimmed">
              {!rows ? <Loader /> : <>
                <i aria-hidden="true" className="fas fa-users fa-2x" />
                <Text mt="md">No {resource} found{search && ' for “' + search + '”'}</Text>
                <small>{search ? 'Try a different search term.' : 'Click “Add ' + role + '” to create the first ' + role.toLowerCase()}</small>
              </>}
            </Table.Td></Table.Tr>}
          </Table.Tbody>
        </Table>
      </div>}
      {matches.length > 0 && <Group p="md" justify="space-between">
        <Text size="sm" c="dimmed">Showing {start + 1} to {Math.min(start + pageSize, matches.length)} of {matches.length} results</Text>
        {pages > 1 && <Pagination size="sm" color="blue" total={pages} value={current} onChange={setPage} />}
      </Group>}
    </Paper>
    {dialog && <MemberDialog base={base} role={role} collegeName={collegeName} dialog={dialog} onClose={() => setDialog(undefined)}
      onSaved={message => {
        if (dialog.mode === 'add' || dialog.mode === 'upload') { setInput(''); apply('') }
        if (dialog.mode === 'edit') setUpdated(dialog.row.id)
        setDialog(undefined)
        setNotice(message)
        refresh()
      }} />}
  </Stack>
}
