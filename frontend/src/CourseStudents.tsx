import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Checkbox, Group, Loader, Paper, Stack, Table, Text, TextInput, Title } from '@mantine/core'
import { CourseDialog, CourseUpload, Icon, Pages, Search } from './CourseControls'
import { matches, personName, useRecords, write, type Person } from './courseApi'

export default function CourseStudents({ base, offeringId }: { base: string; offeringId: string }) {
  const path = base + '/teaching/offerings/' + encodeURIComponent(offeringId)
  const [version, refresh] = useState(0)
  const [filter, setFilter] = useState('')
  const [page, setPage] = useState(1)
  const [mode, setMode] = useState<'add' | 'upload' | ''>('')
  const [removing, setRemoving] = useState<Person>()
  const [notice, setNotice] = useState('')
  const students = useRecords<Person>(path + '/students', version)
  const list = students.data.filter(s => matches([s.studentNo, s.firstName, s.lastName, s.email].join(' '), filter))
  const current = Math.max(1, Math.min(page, Math.ceil(list.length / 10)))
  function updated() {
    setRemoving(undefined)
    setMode('')
    setFilter('')
    setNotice('Enrolments updated.')
    refresh(n => n + 1)
  }
  return <Paper p="md" shadow="sm"><Stack>
    <Group justify="space-between">
      <Title order={3} fz={20}>Enrolled Students <Badge color="blue">{list.length}</Badge></Title>
      <Group gap="xs">
        <Button size="xs" onClick={() => setMode('add')} leftSection={<Icon name="user-plus" />}>Add Students</Button>
        <Button size="xs" variant="outline" onClick={() => setMode('upload')} leftSection={<Icon name="file-excel" />}>Upload Excel</Button>
      </Group>
    </Group>
    <Group justify="space-between">
      <Search placeholder="Search enrolled students..." value={filter} change={v => { setFilter(v); setPage(1) }} />
      <ActionIcon variant="outline" aria-label="Refresh students" title="Refresh students" onClick={() => refresh(n => n + 1)}><Icon name="sync" /></ActionIcon>
    </Group>
    {notice && <Alert withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    {students.error ? <Alert color="red">{students.error}</Alert> : students.loading ? <Loader /> :
      <div style={{ overflowX: 'auto' }}>
        <Table highlightOnHover>
          <Table.Thead bg="#f8f9fa"><Table.Tr>
            <Table.Th>Student ID</Table.Th><Table.Th>Name</Table.Th><Table.Th>Email</Table.Th><Table.Th>Actions</Table.Th>
          </Table.Tr></Table.Thead>
          <Table.Tbody>
            {list.slice((current - 1) * 10, current * 10).map(s => <Table.Tr key={s.id}>
              <Table.Td>{s.studentNo || 'N/A'}</Table.Td><Table.Td>{personName(s)}</Table.Td><Table.Td>{s.email}</Table.Td>
              <Table.Td><ActionIcon color="red" title="Remove from course" aria-label="Remove from course" onClick={() => setRemoving(s)}><Icon name="trash" /></ActionIcon></Table.Td>
            </Table.Tr>)}
            {!list.length && <Table.Tr><Table.Td colSpan={4} ta="center" py="lg">No enrolled students found.</Table.Td></Table.Tr>}
          </Table.Tbody>
        </Table>
      </div>}
    <Pages count={list.length} page={current} change={setPage} />
    {mode === 'add' && <AddStudents path={path + '/students'} close={() => setMode('')} saved={updated} />}
    {mode === 'upload' && <CourseUpload path={path + '/import'} template={base + '/teaching/students/template'} close={() => setMode('')} saved={updated} />}
    {removing && <CourseDialog title="Remove Student" action="Remove" close={() => setRemoving(undefined)} submit={async () => {
      await write(path + '/students/' + encodeURIComponent(removing.id), 'DELETE'); updated()
    }}>Remove {personName(removing)} from this offering?</CourseDialog>}
  </Stack></Paper>
}

function AddStudents({ path, close, saved }: { path: string; close: () => void; saved: () => void }) {
  const [query, setQuery] = useState('')
  const [term, setTerm] = useState('')
  const [selected, setSelected] = useState<Person[]>([])
  useEffect(() => {
    const timer = setTimeout(() => setTerm(query.trim()), 350)
    return () => clearTimeout(timer)
  }, [query])
  const results = useRecords<Person>(term ? path + '?search=' + encodeURIComponent(term) : '')
  const ids = new Set(selected.map(s => s.id))
  function toggle(person: Person) {
    setSelected(ids.has(person.id) ? selected.filter(s => s.id !== person.id) : [...selected, person])
  }
  return <CourseDialog wide title="Add Students to Course" action="Add Selected Students" disabled={!selected.length}
    close={close} submit={async () => { await write(path, 'POST', { ids: [...ids] }); saved() }}>
    <TextInput label="Search Students" placeholder="Search by name, email, or student ID..." value={query}
      onChange={e => setQuery(e.currentTarget.value)}
      onKeyDown={e => { if (e.key === 'Enter') { e.preventDefault(); setTerm(query.trim()) } }}
      rightSection={query && <ActionIcon variant="subtle" aria-label="Clear student search" onClick={() => { setQuery(''); setTerm('') }}><Icon name="times" /></ActionIcon>} />
    <Group justify="space-between">
      <Title order={4}>Available Students</Title>
      <Group gap="xs">
        <Button type="button" size="xs" variant="outline" onClick={() => setSelected([...selected, ...results.data.filter(s => !ids.has(s.id))])}>Select All</Button>
        <Button type="button" size="xs" variant="outline" color="gray" onClick={() => setSelected([])}>Deselect All</Button>
      </Group>
    </Group>
    {results.error && <Alert color="red">{results.error}</Alert>}
    {results.loading ? <Loader /> : <Stack mah={300} style={{ overflowY: 'auto' }}>
      {results.data.map(s => <Checkbox key={s.id} checked={ids.has(s.id)} onChange={() => toggle(s)}
        label={[s.studentNo, personName(s), s.email].filter(Boolean).join(' · ')} />)}
      {!results.data.length && <Text c="dimmed">{term ? 'No available students found.' : 'Search for students to add to this course.'}</Text>}
    </Stack>}
    <Text fw={600}>Selected Students ({selected.length})</Text>
    <Group gap="xs">{selected.map(s => <Button key={s.id} type="button" size="compact-xs" variant="light"
      rightSection={<Icon name="times" />} onClick={() => toggle(s)}>{s.studentNo || personName(s)}</Button>)}</Group>
  </CourseDialog>
}
