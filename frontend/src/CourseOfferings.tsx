import { useState } from 'react'
import { Accordion, ActionIcon, Alert, Badge, Button, Checkbox, Grid, Group, Loader, Modal, Paper, Select, Stack, Text, TextInput, Title, UnstyledButton } from '@mantine/core'
import { courseName, matches, personName, termName, useRecords, write, type Course, type Offering, type Person, type Term } from './courseApi'
import { CourseDialog, Icon, Pages, Search } from './CourseControls'
import { CourseInfo } from './CourseInfo'
import CourseStudents from './CourseStudents'
import AssessmentManager from './AssessmentManager'

type Props = { collegeId: string; courses: Course[]; course?: Course; batch: boolean; back: () => void; add: () => void }
const byYear = (a: Term, b: Term) => b.academicYear - a.academicYear || b.trimesterNumber - a.trimesterNumber

export default function CourseOfferings({ collegeId, courses, course, batch, back, add }: Props) {
  const base = '/api/colleges/' + encodeURIComponent(collegeId)
  const admin = base + '/workspace'
  const [revision, refresh] = useState(0)
  const offers = useRecords<Offering>((course ? base + '/tutor' : admin) + '/offerings', revision)
  const terms = useRecords<Term>(course ? '' : admin + '/trimesters')
  const tutors = useRecords<Person>(course ? '' : admin + '/tutors')
  const [term, setTerm] = useState<string | null>(null)
  const [selected, select] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [notice, setNotice] = useState('')
  const [dialog, setDialog] = useState<'edit' | 'delete' | ''>('')
  const [assessment, setAssessment] = useState(false)
  const error = offers.error || terms.error || tutors.error
  if (error) return <Alert color="red">{error}</Alert>
  if (offers.loading || terms.loading || tutors.loading) return <Loader />

  const mine = offers.data.filter(o => o.courseId === course?.id).sort(byYear)
  const firstPopulatedTerm = batch ? undefined : terms.data.find(t => offers.data.some(o => o.trimesterId === t.id))
  const termId = term ?? firstPopulatedTerm?.id ?? terms.data[0]?.id ?? ''
  const list = offers.data.filter(o => o.trimesterId === termId && matches(courseName(o), search)).sort((a,b) => a.courseCode.localeCompare(b.courseCode))
  const current = Math.max(1, Math.min(page, Math.ceil(list.length / 10)))
  const offering = course ? mine.find(o => o.id === selected) ?? mine[0] : list.find(o => o.id === selected)
  const info = course ?? courses.find(c => c.id === offering?.courseId)
  const tutorData = tutors.data.map(t => ({ value: t.id, label: personName(t) + ' · ' + t.email }))
  const active = courses.filter(c => c.isActive)
  const changeTerm = (value: string | null) => { setTerm(value); select(null); setPage(1); setSearch('') }
  const trimester = <Select label="Current Trimester" allowDeselect={false} value={termId} onChange={changeTerm}
    data={terms.data.map(t => ({ value: t.id, label: termName(t) }))} />
  function saved(message: string) {
    setDialog('')
    setNotice(message)
    refresh(n => n + 1)
  }

  if (batch) return <Stack>
    <Group justify="space-between"><Title order={2} fz={32}>Add Course Offerings</Title><Button variant="outline" onClick={back}>Back to Course Offerings</Button></Group>
    <Paper p="md" shadow="sm">{trimester}</Paper>
    {termId ? <Batch key={termId} termId={termId} courses={active} tutors={tutorData} offers={offers.data}
      path={admin + '/offerings/batch'} done={() => { back(); changeTerm(termId); saved('Course offerings created.') }} />
      : <Alert>Create an active trimester first.</Alert>}
  </Stack>

  const assessmentDialog = assessment && offering && <Modal opened size="90%" onClose={() => setAssessment(false)} title="Manage Assessments">
    <AssessmentManager key={offering.id} collegeId={collegeId} tutor={!!course} offeringId={offering.id} />
  </Modal>
  const students = offering && <CourseStudents key={offering.id} base={base} offeringId={offering.id} />
  if (course) return <Stack>
    <Group justify="space-between"><Title order={2}>Course Configuration</Title><Button onClick={back} variant="outline">Back to Courses</Button></Group>
    <Paper p="md" shadow="sm">
      <Group align="end" justify="space-between">
        <Select label="Current Trimester" allowDeselect={false} value={offering?.id ?? null} onChange={select}
          data={mine.map(o => ({ value: o.id, label: termName(o) }))} />
        {offering && <Button variant="outline" onClick={() => setAssessment(true)}>Manage Assessments</Button>}
      </Group>
    </Paper>
    <CourseInfo course={course} />
    {students || <Alert>No assigned offering available.</Alert>}
    {assessmentDialog}
  </Stack>

  return <Stack gap="lg">
    <Group justify="space-between"><Title order={2} fz={32}>Course Offerings</Title>
      <Button color="#198754" leftSection={<Icon name="plus" />} onClick={add}>Add Course Offering</Button>
    </Group>
    {notice && <Alert withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    <Grid>
      <Grid.Col span={{ base: 12, lg: 4 }}>
        <Paper shadow="sm" p="md"><Stack>
          <Group><Title order={3} fz={20}>Course List</Title><Badge color="blue">{list.length}</Badge></Group>
          {trimester}
          <Search placeholder="Search by course name or code..." value={search} change={v => { setSearch(v); setPage(1); select(null) }} />
          {!list.length && <Text c="dimmed">No course offerings found.</Text>}
          {list.slice((current - 1) * 10, current * 10).map(o => <Paper key={o.id} withBorder p="sm" bg={selected === o.id ? 'blue.0' : undefined}>
            <Group gap="xs" wrap="nowrap">
              <UnstyledButton flex={1} onClick={() => select(o.id)}>
                <Text fw={600}>{o.courseName}</Text><Text size="sm" c="dimmed">{o.courseCode} · {o.tutorName || 'Unassigned'}</Text>
              </UnstyledButton>
              <ActionIcon color="green" title="Edit" aria-label="Edit" onClick={() => { select(o.id); setDialog('edit') }}><Icon name="edit" /></ActionIcon>
              <ActionIcon color="red" title="Delete" aria-label="Delete" onClick={() => { select(o.id); setDialog('delete') }}><Icon name="trash" /></ActionIcon>
            </Group>
          </Paper>)}
          <Pages page={current} count={list.length} change={setPage} />
        </Stack></Paper>
      </Grid.Col>
      <Grid.Col span={{ base: 12, lg: 8 }}>
        <Stack>
          <Paper p="lg" shadow="sm"><Title order={3} fz={20}>Course Offering Details</Title>
            {offering && info ? <Stack mt="md">
              <Title order={4}>{courseName(info)}</Title>
              <Text>{termName(offering)} · {offering.tutorName || 'Unassigned'}</Text>
              <Text>{info.qualificationName} · Level {info.level || 'N/A'}</Text>
              <Text>{info.description}</Text>
              {info.outcomes.map(lo => <Text key={lo.id}><strong>{lo.loName}</strong> {lo.description}</Text>)}
              <Group><Button variant="outline" onClick={() => setAssessment(true)}>Manage Assessments</Button></Group>
            </Stack> : <Stack ta="center" py={64}><Title order={4}>Select a Course</Title>
              <Text c="dimmed">Choose a course from the list to view and edit its details.</Text></Stack>}
          </Paper>
          {students}
        </Stack>
      </Grid.Col>
    </Grid>
    {assessmentDialog}
    {dialog === 'edit' && offering && <EditOffering offering={offering} courses={active} tutors={tutorData} terms={terms.data}
      close={() => setDialog('')} save={async values => {
        await write(admin + '/offerings/' + encodeURIComponent(offering.id), 'PUT', values)
        setTerm(values.trimesterId); setPage(1); setSearch(''); saved('Offering updated.')
      }} />}
    {dialog === 'delete' && offering && <CourseDialog title="Delete Course Offering" action="Delete" close={() => setDialog('')}
      submit={async () => {
        await write(admin + '/offerings/' + encodeURIComponent(offering.id), 'DELETE')
        select(null); saved('Offering deleted.')
      }}>
      <Text>Delete {courseName(offering)} for {termName(offering)}?</Text>
      <Alert color="red">This permanently deletes this offering's enrolments, assessments, outcome mappings, grades and retakes. This cannot be undone.</Alert>
    </CourseDialog>}
  </Stack>
}

type Options = { value: string; label: string }[]
type Assignment = { expectedAssessmentCount?: number; courseId: string; trimesterId: string; tutorId: string | null }

function EditOffering({ offering, courses, tutors, terms, close, save }: {
  offering: Offering; courses: Course[]; tutors: Options; terms: Term[]; close: () => void; save: (item: Assignment) => Promise<void>
}) {
  const [courseId, setCourse] = useState(offering.courseId)
  const [count, setCount] = useState(String(offering.expectedAssessmentCount))
  const [tutorId, setTutor] = useState(offering.tutorId)
  const [trimesterId, setTrimester] = useState(offering.trimesterId)
  return <CourseDialog title="Edit Course Offering" action="Update" close={close} submit={() => save({ courseId, tutorId, trimesterId, expectedAssessmentCount: courseId === offering.courseId ? Number(count) : undefined })}>
    <Select label="Current Trimester" required allowDeselect={false} data={terms.map(t => ({ value: t.id, label: termName(t) }))}
      value={trimesterId} onChange={v => v && setTrimester(v)} />
    <Select label="Course" required searchable allowDeselect={false} data={courses.map(c => ({ value: c.id, label: courseName(c) }))}
      value={courseId} onChange={v => v && setCourse(v)} />
    {courseId === offering.courseId && <TextInput label="Number of Assessments" type="number" required min={1} step={1}
      value={count} onChange={e => setCount(e.currentTarget.value)} />}
    <Select label="Tutor" clearable searchable data={tutors} placeholder="Select Tutor (Optional)" value={tutorId} onChange={setTutor} />
  </CourseDialog>
}

function Batch({ termId, courses, tutors, offers, path, done }: {
  termId: string; courses: Course[]; tutors: Options; offers: Offering[]; path: string; done: () => void
}) {
  const [loaded, setLoaded] = useState(false)
  const [chosen, setChosen] = useState<string[]>([])
  const [assignments, setAssignments] = useState<Record<string,string | null>>({})
  const [confirm, setConfirm] = useState(false)
  const existing = new Set(offers.filter(o => o.trimesterId === termId).map(o => o.courseId))
  const available = courses.filter(c => !existing.has(c.id))
  const groups = [...new Set(courses.map(c => c.qualificationName || 'No qualification'))]
  return <Stack>
    <Group>
      <Button onClick={() => setLoaded(true)}>Load Courses</Button>
      <Button variant="outline" disabled={!loaded} onClick={() => setChosen(available.map(c => c.id))}>Select All</Button>
      <Button variant="outline" disabled={!chosen.length} onClick={() => setChosen([])}>Deselect All</Button>
      <Button disabled={!chosen.length} onClick={() => setConfirm(true)}>Save All ({chosen.length})</Button>
    </Group>
    {loaded && !available.length && <Alert>No more courses are available for this trimester.</Alert>}
    {loaded && <Accordion multiple defaultValue={groups} variant="separated">
      {groups.map(group => <Accordion.Item value={group} key={group} bg="white">
        <Accordion.Control>{group}</Accordion.Control>
        <Accordion.Panel><Stack>
          {courses.filter(c => (c.qualificationName || 'No qualification') === group).map(c =>
            <Group key={c.id} justify="space-between">
              <Checkbox label={courseName(c)} disabled={existing.has(c.id)} checked={chosen.includes(c.id)}
                onChange={() => setChosen(ids => ids.includes(c.id) ? ids.filter(id => id !== c.id) : [...ids, c.id])} />
              {existing.has(c.id) ? <Badge color="gray">Already offered</Badge> :
                <Select searchable clearable aria-label={'Tutor for ' + c.courseCode} placeholder="Search tutor by name..."
                  data={tutors} value={assignments[c.id] ?? null} onChange={v => setAssignments({ ...assignments, [c.id]: v })} />}
            </Group>)}
        </Stack></Accordion.Panel>
      </Accordion.Item>)}
    </Accordion>}
    {confirm && <CourseDialog title="Create Course Offerings" action="Save All" close={() => setConfirm(false)} submit={async () => {
      await write(path, 'POST', { items: chosen.map(courseId => ({ courseId, trimesterId: termId, tutorId: assignments[courseId] ?? null })) })
      done()
    }}>Create {chosen.length} course offerings for the selected trimester?</CourseDialog>}
  </Stack>
}
