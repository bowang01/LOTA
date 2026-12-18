import { CourseInfo } from './CourseInfo'
import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Checkbox, Group, Loader, Paper, Select, SimpleGrid, Stack, Table, Text, Textarea, TextInput, Title } from '@mantine/core'
import { courseName, matches, qualificationOptions, useRecords, write, type Course, type Outcome, type Qualification } from './courseApi'
import { CourseDialog, CourseUpload, Icon, Pages, Search } from './CourseControls'
import CourseOfferings from './CourseOfferings'

type Props = { collegeId: string; tutor: boolean; offerings: boolean }
type Mode = 'details' | 'edit' | 'add' | 'delete' | 'upload' | 'configure' | 'batch' | ''

export default function Courses({ collegeId, tutor, offerings }: Props) {
  const base = '/api/colleges/' + encodeURIComponent(collegeId)
  const path = base + (tutor ? '/teaching/courses' : '/workspace/courses')
  const [initial] = useState(() => new URLSearchParams(location.search))
  const [search, setSearch] = useState(initial.get('searchTerm') ?? '')
  const [mode, setMode] = useState<Mode>(initial.has('details') ? 'details' : initial.has('edit') ? 'edit'
    : offerings && initial.has('add') ? 'batch' : tutor && initial.has('courseId') ? 'configure' : '')
  const [id, setId] = useState(initial.get('details') ?? initial.get('edit') ?? initial.get('courseId') ?? '')
  const [version, setVersion] = useState(0)
  const [notice, setNotice] = useState('')
  const [selected, setSelected] = useState<string[]>([])
  const [deleting, setDeleting] = useState<Course[]>([])
  const pageKey = path + '/page'
  const [page, setPage] = useState(() => search ? 1 : Number(localStorage.getItem(pageKey)) || 1)
  const courses = useRecords<Course>(path, version)
  const qualifications = useRecords<Qualification>(tutor || offerings ? '' : base + '/workspace/qualifications')
  const current = courses.data.find(c => c.id === id)
  const results = courses.data.filter(c => matches(courseName(c), search))
  const active = Math.max(1, Math.min(page, Math.ceil(results.length / 10)))
  const visible = results.slice((active - 1) * 10, active * 10)
  const checked = visible.filter(c => selected.includes(c.id)).length

  useEffect(() => {
    if (!courses.loading && !courses.error && !search) localStorage.setItem(pageKey, String(active))
  }, [courses.loading, courses.error, active, pageKey, search])

  function show(next: Mode, course?: Course) {
    setId(course?.id ?? '')
    setMode(next)
    const query = next === 'batch' ? '?add=1' : course && (next === 'configure' || next === 'details')
      ? '?' + (next === 'configure' ? 'courseId' : 'details') + '=' + encodeURIComponent(course.id) : ''
    history.replaceState(null, '', location.pathname + query)
    if (next === 'details' || next === 'configure' || next === 'batch') window.scrollTo(0, 0)
  }
  const close = () => show('')
  function saved(message: string) {
    close()
    setNotice(message)
    setSelected([])
    setVersion(n => n + 1)
  }
  function toggleAll() {
    const ids = visible.map(c => c.id)
    setSelected(prev => checked === visible.length ? prev.filter(key => !ids.includes(key)) : [...new Set([...prev, ...ids])])
  }
  function remove(items: Course[]) { setDeleting(items); show('delete') }

  if (courses.error || qualifications.error) return <Alert color="red">{courses.error || qualifications.error}</Alert>
  if (courses.loading || qualifications.loading) return <Loader />
  if (['details','configure','edit'].includes(mode) && !current) return <Stack>
    <Alert color="orange">This course is unavailable in the current college.</Alert><Button onClick={close}>Back to Courses</Button>
  </Stack>
  if (offerings || (tutor && mode === 'configure')) return <CourseOfferings collegeId={collegeId}
    courses={courses.data} course={tutor ? current : undefined} batch={mode === 'batch'} back={close} add={() => show('batch')} />
  if (mode === 'details' && current) return <Stack>
    <Group justify="space-between"><Title order={2}>Course Details</Title><Button variant="outline" onClick={close}>Back to Courses</Button></Group>
    <CourseInfo course={current} />
  </Stack>
  return <Stack gap="lg">
    <Group justify="space-between">
      <Title order={2} fz={32}>{tutor ? 'My Courses' : 'Manage Courses'}</Title>
      {!tutor && <Group gap="xs">
        <Button color="#198754" leftSection={<Icon name="plus" />} onClick={() => show('add')}>Add Course</Button>
        <Button variant="outline" color="#198754" leftSection={<Icon name="file-excel" />} onClick={() => show('upload')}>Upload Excel</Button>
      </Group>}
    </Group>
    {notice && <Alert withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    <Paper shadow="sm" radius="sm">
      <Group p="md" justify="space-between">
        <Group gap="xs"><Text c="blue" fz={20}><Icon name="book" /></Text><Title order={3} fz={20}>Course List</Title>
          <Badge radius="sm" color="#0d6efd" size="lg">{results.length}</Badge>
          {search && <Badge radius="sm" color="cyan" tt="none" maw={190}>“{search}”</Badge>}
        </Group>
        <Search value={search} change={value => { setPage(1); setSearch(value); setSelected([]) }} placeholder="name or code..." />
      </Group>
      {selected.length > 0 && <Group px="md" py="xs">
        <Button size="xs" color="blue" variant="outline" onClick={() => setSelected([...new Set([...selected, ...visible.map(c => c.id)])])}>Select All</Button>
        <Button size="xs" color="gray" variant="outline" onClick={() => setSelected([])}>Deselect All</Button>
        <Button size="xs" color="red" onClick={() => remove(results.filter(c => selected.includes(c.id)))}>Delete Selected ({selected.length})</Button>
      </Group>}
      <div style={{ overflowX: 'auto' }}>
        <Table highlightOnHover verticalSpacing={9}>
          <Table.Thead bg="#f8f9fa"><Table.Tr>
            {!tutor && <Table.Th w={40}><Checkbox aria-label="Select all courses on this page" disabled={!visible.length} size="xs"
              checked={!!checked && checked === visible.length} indeterminate={checked > 0 && checked < visible.length} onChange={toggleAll} /></Table.Th>}
            <Table.Th>Course Name</Table.Th><Table.Th>Course Code</Table.Th>
            <Table.Th visibleFrom="sm">Level</Table.Th><Table.Th visibleFrom="sm">Qualification</Table.Th>
            <Table.Th visibleFrom="md">Description</Table.Th><Table.Th visibleFrom="lg">Learning Outcomes</Table.Th><Table.Th>Actions</Table.Th>
          </Table.Tr></Table.Thead>
          <Table.Tbody>{visible.map(c => {
            const names = c.outcomes.map(lo => lo.loName).join(', ')
            return <Table.Tr key={c.id}>
              {!tutor && <Table.Td><Checkbox size="xs" aria-label={'Select ' + c.courseCode} checked={selected.includes(c.id)}
                onChange={() => setSelected(ids => ids.includes(c.id) ? ids.filter(key => key !== c.id) : [...ids, c.id])} /></Table.Td>}
              <Table.Td>{c.courseName}</Table.Td><Table.Td>{c.courseCode}</Table.Td>
              <Table.Td visibleFrom="sm"><Badge radius="sm" color="cyan">{c.level || 'N/A'}</Badge></Table.Td>
              <Table.Td visibleFrom="sm">{c.qualificationName || 'No qualification'}</Table.Td>
              <Table.Td visibleFrom="md" title={c.description}><Text size="sm" truncate maw={140}>{c.description || 'No description'}</Text></Table.Td>
              <Table.Td visibleFrom="lg" title={names}><Text size="sm" truncate maw={150}>{names || 'No learning outcomes'}</Text></Table.Td>
              <Table.Td><ActionIcon.Group>
                <ActionIcon color="cyan" title="View Details" aria-label="View Details" onClick={() => show('details', c)}><Icon name="eye" /></ActionIcon>
                <ActionIcon color="#198754" title="Edit" aria-label="Edit" onClick={() => show('edit', c)}><Icon name="edit" /></ActionIcon>
                {tutor ? <ActionIcon color="yellow" title="Course Configuration" aria-label="Course Configuration" onClick={() => show('configure', c)}><Icon name="cog" /></ActionIcon>
                  : <ActionIcon color="#dc3545" title="Delete" aria-label="Delete" onClick={() => remove([c])}><Icon name="trash" /></ActionIcon>}
              </ActionIcon.Group></Table.Td>
            </Table.Tr>
          })}
          {!results.length && <Table.Tr><Table.Td colSpan={tutor ? 7 : 8} ta="center" py="xl" c="dimmed">No courses found{search && ' for “' + search + '”'}</Table.Td></Table.Tr>}
          </Table.Tbody>
        </Table>
      </div>
      <Pages count={results.length} page={active} change={setPage} />
    </Paper>
    {(mode === 'add' || mode === 'edit') && <Editor current={current} path={path} tutor={tutor} qualifications={qualifications.data}
      close={close} saved={() => saved(current ? 'Course updated.' : 'Course added.')} />}
    {mode === 'upload' && <CourseUpload path={path + '/import'} template={path + '/template'} qualifications={qualifications.data}
      close={close} saved={() => saved('Course import completed.')} />}
    {mode === 'delete' && <CourseDialog title="Delete Courses" action="Delete" close={close} submit={async () => {
      await write(path + '/delete', 'POST', { ids: deleting.map(c => c.id) }); saved('Selected courses deleted.')
    }}>
      <Text>Delete {deleting.map(courseName).join(', ')} and their learning outcomes?</Text>
      <Alert color="orange">Courses with linked offerings cannot be deleted.</Alert>
    </CourseDialog>}
  </Stack>
}

function Editor({ current, path, tutor, qualifications, close, saved }: {
  current?: Course; path: string; tutor: boolean; qualifications: Qualification[]; close: () => void; saved: () => void
}) {
  const [name, setName] = useState(current?.courseName ?? '')
  const [count, setCount] = useState(String(current?.expectedAssessmentCount ?? ''))
  const [code, setCode] = useState(current?.courseCode ?? '')
  const [qualificationId, setQualification] = useState(current?.qualificationId ?? null)
  const [description, setDescription] = useState(current?.description ?? '')
  const [outcomes, setOutcomes] = useState<Outcome[]>(current?.outcomes ?? [])
  function patch(i: number, values: Partial<Outcome>) {
    setOutcomes(items => items.map((lo, index) => index === i ? { ...lo, ...values } : lo))
  }
  async function submit() {
    const url = path + (current ? '/' + encodeURIComponent(current.id) : '')
    await write(url, current ? 'PUT' : 'POST', tutor ? { description, outcomes } : { name, code, expectedAssessmentCount: Number(count), qualificationId, description, outcomes })
    saved()
  }
  return <CourseDialog wide title={current ? 'Edit Course' : 'Add Course'} action={current ? 'Update' : 'Add'}
    close={close} submit={submit} disabled={!tutor && !qualificationId}>
    {tutor && <Title order={4}>Course Information (Read Only)</Title>}
    <SimpleGrid cols={{ base: 1, sm: 2 }}>
      <TextInput label="Course Name" required={!tutor} readOnly={tutor} maxLength={100} value={name} onChange={e => setName(e.currentTarget.value)} />
      <TextInput label="Course Code" required={!tutor} readOnly={tutor} maxLength={50} value={code} onChange={e => setCode(e.currentTarget.value)} />
      <TextInput label="Number of Assessments" type="number" required={!tutor} readOnly={tutor} min={1} step={1}
        description={current && !tutor ? 'Changes apply to future offerings only.' : undefined}
        value={count} onChange={e => setCount(e.currentTarget.value)} />
      {tutor && <TextInput label="Level" value={current?.level || 'N/A'} readOnly />}
      {tutor ? <TextInput label="Qualification" readOnly value={current?.qualificationName ?? 'N/A'} /> :
        <Select label="Qualification" searchable required placeholder="Select Qualification" value={qualificationId} onChange={setQualification}
          data={qualificationOptions(qualifications)} />}
    </SimpleGrid>
    {tutor && <Title order={4}>Editable Fields</Title>}
    <Textarea label="Description" rows={3} maxLength={255} value={description} onChange={e => setDescription(e.currentTarget.value)} />
    <Title order={4}>Learning Outcomes</Title>
    {outcomes.map((lo, i) => <Group key={lo.id ?? i} align="end" wrap="nowrap" gap="xs">
      <TextInput w="30%" label="LO Name" value={lo.loName} required maxLength={50} onChange={e => patch(i, { loName: e.currentTarget.value })} />
      <TextInput flex={1} miw={0} label="Description" value={lo.description} required maxLength={255} onChange={e => patch(i, { description: e.currentTarget.value })} />
      <ActionIcon type="button" mb={4} color="red" aria-label="Remove learning outcome" onClick={() => setOutcomes(outcomes.filter((_, j) => j !== i))}><Icon name="trash" /></ActionIcon>
    </Group>)}
    <Button type="button" w="fit-content" leftSection={<Icon name="plus" />} onClick={() => setOutcomes([...outcomes, { loName: '', description: '' }])}>Add Learning Outcome</Button>
  </CourseDialog>
}
