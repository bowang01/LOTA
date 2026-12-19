import { apiFetch } from './api'
import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Anchor, Badge, Button, Checkbox, Group, Loader, Paper, Stack, Table, Text, TextInput, Title } from '@mantine/core'
import TrimesterForm, { type Dialog } from './TrimesterForm'

export type Trimester = { id: string; academicYear: number; trimesterNumber: number; isActive: boolean; createdDate: string | null }
const dateFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: '2-digit', year: 'numeric' })

export default function Trimesters({ collegeId, collegeName }: { collegeId: string; collegeName: string }) {
  const path = '/api/colleges/' + encodeURIComponent(collegeId) + '/workspace/trimesters'
  const [input, setInput] = useState(() => new URLSearchParams(location.search).get('searchTerm') ?? '')
  const [search, setSearch] = useState(input.trim())
  const [dialog, setDialog] = useState<Dialog>()
  const [selected, setSelected] = useState<string[]>([])
  const [rows, setRows] = useState<Trimester[]>([])
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  const [refresh, setRefresh] = useState(0)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    if (input.trim().length === 1 || dialog) return
    const timer = setTimeout(() => setSearch(input.trim()), 500)
    return () => clearTimeout(timer)
  }, [input, dialog])

  useEffect(() => {
    const abort = new AbortController()
    const query = search ? '?searchTerm=' + encodeURIComponent(search) : ''
    history.replaceState(null, '', '/trimesters' + query)
    async function load() {
      setLoading(true)
      setRows([])
      setSelected([])
      setError('')
      try {
        if (search && !/^\d{4}$/.test(search)) throw new Error('Enter a four-digit academic year.')
        const response = await apiFetch(path + (search ? '?academicYear=' + search : ''), { cache: 'no-store', signal: abort.signal })
        if (!response.ok) throw new Error('Unable to load trimesters.')
        const records = await response.json()
        if (!abort.signal.aborted) setRows(records)
      } catch (cause) {
        if (!abort.signal.aborted) setError(cause instanceof Error ? cause.message : 'Unable to load trimesters.')
      } finally {
        if (!abort.signal.aborted) setLoading(false)
      }
    }
    void load()
    return () => abort.abort()
  }, [path, search, refresh])

  function clear() { setInput(''); setSearch('') }
  function saved(notice: string) {
    if (dialog?.mode !== 'delete') clear()
    setDialog(undefined)
    setMessage(notice)
    setRefresh(n => n + 1)
  }
  const all = rows.length > 0 && selected.length === rows.length
  const selectAll = () => setSelected(rows.map(row => row.id))
  return <Stack gap="lg" className="trimester-page">
    <Group justify="space-between">
      <Title order={2} fz={32}>Manage Trimesters</Title>
      <Button color="#198754" leftSection={<i aria-hidden="true" className="fas fa-plus" />} onClick={() => setDialog({ mode: 'add' })}>Add Trimester</Button>
    </Group>
    {message && <Alert withCloseButton onClose={() => setMessage('')}>{message}</Alert>}
    <Paper shadow="sm" radius="sm">
      <Group p="md" justify="space-between">
        <Group gap="xs">
          <i aria-hidden="true" className="fas fa-calendar-alt" style={{ color: '#0d6efd', fontSize: 20 }} />
          <Title order={3} fz={20}>Trimester List</Title>
          {rows.length > 0 && <Badge color="#0d6efd" radius="sm" size="lg">{rows.length}</Badge>}
          {search && <Badge color="#0dcaf0" radius="sm" tt="none">“{search}”</Badge>}
        </Group>
        <form onSubmit={e => { e.preventDefault(); setSearch(input.trim()) }}>
          <Group gap={0} wrap="nowrap">
            <TextInput size="sm" aria-label="Academic year search" placeholder="academic year..." inputMode="numeric"
              leftSection={<i aria-hidden="true" className="fas fa-search" />} value={input} onChange={e => setInput(e.currentTarget.value)} />
            <ActionIcon size={36} color="gray" variant="outline" type="submit" aria-label="Search" title="Search"><i aria-hidden="true" className="fas fa-search" /></ActionIcon>
            {search && <ActionIcon size={36} color="red" variant="outline" type="button" aria-label="Clear Search" title="Clear Search" onClick={clear}><i aria-hidden="true" className="fas fa-times" /></ActionIcon>}
          </Group>
        </form>
      </Group>
      {selected.length > 0 && <Group px="md" py="xs">
        <Button size="xs" variant="outline" color="blue" onClick={selectAll} leftSection={<i aria-hidden="true" className="fas fa-check-square" />}>Select All</Button>
        <Button size="xs" variant="outline" color="gray" onClick={() => setSelected([])} leftSection={<i aria-hidden="true" className="fas fa-square" />}>Deselect All</Button>
        <Button size="xs" color="#dc3545" leftSection={<i aria-hidden="true" className="fas fa-trash" />}
          onClick={() => setDialog({ mode: 'delete', rows: rows.filter(r => selected.includes(r.id)) })}>Delete Selected ({selected.length})</Button>
      </Group>}
      {error ? <Alert color="red">{error}</Alert> : <div style={{ overflowX: 'auto' }}>
        <Table highlightOnHover style={{ whiteSpace: 'nowrap' }} verticalSpacing={8} horizontalSpacing={8}>
          <Table.Thead bg="#f8f9fa"><Table.Tr>
            <Table.Th w={40}><Checkbox size="xs" aria-label="Select all trimesters" checked={all} disabled={!rows.length}
              indeterminate={selected.length > 0 && !all} onChange={() => all ? setSelected([]) : selectAll()} /></Table.Th>
            <Table.Th>Academic Year</Table.Th><Table.Th>Trimester</Table.Th>
            <Table.Th visibleFrom="sm">Status</Table.Th><Table.Th visibleFrom="md">Created Date</Table.Th><Table.Th>Actions</Table.Th>
          </Table.Tr></Table.Thead>
          <Table.Tbody>
            {rows.map(row => <Table.Tr key={row.id}>
              <Table.Td><Checkbox size="xs" aria-label={`Select ${row.academicYear} T${row.trimesterNumber}`} checked={selected.includes(row.id)}
                onChange={() => setSelected(ids => ids.includes(row.id) ? ids.filter(id => id !== row.id) : [...ids, row.id])} /></Table.Td>
              <Table.Td fw={600}>{row.academicYear}</Table.Td>
              <Table.Td><Badge radius="sm" size="lg" fz={16} tt="none" color="#0dcaf0">Trimester {row.trimesterNumber}</Badge></Table.Td>
              <Table.Td visibleFrom="sm"><Badge radius="sm" tt="none" color={row.isActive ? '#198754' : '#6c757d'}>{row.isActive ? 'Active' : 'Inactive'}</Badge></Table.Td>
              <Table.Td visibleFrom="md">{row.createdDate ? dateFormat.format(new Date(row.createdDate)) : 'N/A'}</Table.Td>
              <Table.Td><ActionIcon.Group>
                <ActionIcon color="#198754" title="Edit" aria-label="Edit" onClick={() => setDialog({ mode: 'edit', row })}><i aria-hidden="true" className="fas fa-edit" /></ActionIcon>
                <ActionIcon color="#dc3545" title="Delete" aria-label="Delete" onClick={() => setDialog({ mode: 'delete', rows: [row] })}><i aria-hidden="true" className="fas fa-trash" /></ActionIcon>
              </ActionIcon.Group></Table.Td>
            </Table.Tr>)}
            {!rows.length && <Table.Tr><Table.Td colSpan={6} ta="center" py="xl" c="dimmed">
              {loading ? <Loader /> : <>
                <i aria-hidden="true" className={search ? 'fas fa-search fa-2x' : 'fas fa-calendar-alt fa-2x'} />
                <Text mt="md">No trimesters found{search && ' for “' + search + '”'}</Text>
                {search ? <>Try a different search term or <Anchor component="button" onClick={clear}>clear search</Anchor></>
                  : <small>Click “Add Trimester” to create the first trimester</small>}
              </>}
            </Table.Td></Table.Tr>}
          </Table.Tbody>
        </Table>
      </div>}
    </Paper>
    {dialog && <TrimesterForm dialog={dialog} collegeName={collegeName} path={path} onCancel={() => setDialog(undefined)} onSaved={saved} />}
  </Stack>
}
