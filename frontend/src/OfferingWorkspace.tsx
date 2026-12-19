import { apiFetch } from './api'
import { Fragment, useEffect, useState } from 'react'
import { Alert, Badge, Button, Group, Loader, Modal, Paper, Select, Stack, Switch, Table, Text, TextInput, Title } from '@mantine/core'
import { CourseDialog, Icon } from './CourseControls'
import { useRecords, write } from './courseApi'
import type { AssessmentGroup } from './AssessmentManager'
import ScoreSheet, { type Sheet } from './ScoreSheet'
import { passed, percentage, courseResult } from './resultMath'

type Student = Sheet['students'][number]
type Mark = Sheet['outcomes'][number] & {
  assessment: string; score?: number; retake: boolean; absent: boolean; history: number[]
}
type Retake = { student: Student; marks: Mark[] }

export default function OfferingWorkspace({ collegeId, tutor }: { collegeId: string; tutor: boolean }) {
  const base = '/api/colleges/' + encodeURIComponent(collegeId)
  const offerings = useRecords<AssessmentGroup>(base + '/assessments/management?tutor=' + tutor)
  const label = tutor ? 'Course' : 'Course Offering'
  const [id, select] = useState<string | null>(() => new URLSearchParams(location.search).get('courseOfferingId'))
  const [all, includeAll] = useState(!!id)
  const group = offerings.data.find(g => g.id === id)
  function choose(value: string | null) {
    select(value)
    history.replaceState(null, '', location.pathname + (value ? '?courseOfferingId=' + encodeURIComponent(value) : ''))
  }
  return <Stack gap="md">
    <div><Title order={2} fz={32}><span style={{ color: '#0d6efd' }}><Icon name="chart-line" /></span> Student LO Results</Title>
      <Text c="dimmed">View and manage student learning outcome results for {tutor ? 'your courses' : 'course offerings'}</Text>
    </div>
    <Paper p="md" shadow="sm" radius="md">
      <Title order={3} fz={20} mb="sm"><span style={{ color: '#0d6efd' }}><Icon name="filter" /></span> Select {label}</Title>
      {offerings.loading ? <Loader /> : offerings.error ? <Alert color="red">{offerings.error}</Alert> :
        <Select label={label} placeholder="Type to search course code or name..." searchable clearable maw={560}
          value={group?.id ?? null} onChange={choose} nothingFoundMessage="No matching courses"
          data={offerings.data.filter(g => g.current || all).map(g => ({ value: g.id,
            label: g.courseCode + ' - ' + g.courseName + ' - Tri ' + g.trimesterNumber + ' ' + g.academicYear }))} />}
      {offerings.data.some(g => !g.current) && <Switch mt="sm" label="Include other trimesters" checked={all}
        onChange={e => { includeAll(e.currentTarget.checked); if (!e.currentTarget.checked && !group?.current) choose(null) }} />}
    </Paper>
    {!offerings.loading && !offerings.error && (!group ?
      <Paper p={48} shadow="sm" ta="center" c="dimmed"><Text fz={32}><Icon name="chart-line" /></Text>
        <Text>{id ? 'Course offering unavailable.' : 'Please select a ' + label.toLowerCase() + ' from the dropdown above to view learning outcome results.'}</Text>
      </Paper> : !group.assessments.length ? <Alert title="No Results Found">No assessments for this course offering.</Alert>
        : <Results key={group.id} group={group} collegeId={collegeId} base={base} />)}
  </Stack>
}

function Results({ group, collegeId, base }: { group: AssessmentGroup; collegeId: string; base: string }) {
  const [sheets, setSheets] = useState<Sheet[]>()
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [version, refresh] = useState(0)
  const [dialog, setDialog] = useState<Retake>()
  const [edit, setEdit] = useState<string>()
  const assessments = group.assessments
  useEffect(() => {
    const abort = new AbortController()
    Promise.all(assessments.map(async a => {
      const r = await apiFetch(base + '/assessments/' + encodeURIComponent(a.id) + '/scores', { signal: abort.signal, cache: 'no-store' })
      if (!r.ok) throw new Error('Unable to load all assessments. Check your access and try again.')
      return r.json() as Promise<Sheet>
    })).then(data => { if (!abort.signal.aborted) setSheets(data) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, assessments, version])
  function reload(message = '') {
    setDialog(undefined)
    setEdit(undefined)
    setNotice(message)
    setSheets(undefined)
    setError('')
    refresh(n => n + 1)
  }
  if (error) return <Alert color="red">{error} <Button variant="subtle" onClick={() => reload()}>Retry</Button></Alert>
  if (!sheets) return <Loader />
  const students = sheets[0].students
  const records = sheets.map(sheet => new Map(sheet.scores.map(row => [row.studentId, row])))
  return <>
    <Paper p="md" shadow="sm" radius="md">
      <Group justify="space-between">
        <Title order={3} fz={24}><span style={{ color: '#0d6efd' }}><Icon name="graduation-cap" /></span> Student LO Results - {group.courseName} ({assessments.length}/{group.expectedAssessmentCount} assessments)</Title>
        <Badge color="#198754" tt="none" size="lg">{students.length} Students</Badge>
      </Group>
      <Text c="dimmed" size="sm" mt="xs">{assessments.map(a => a.assessmentName + ' ' + a.weight + '%').join(' · ')}</Text>
    </Paper>
    {notice && <Alert color="green">{notice}</Alert>}
    {!students.length ? <Alert title="No Results Found">No active students found. Check enrolments and Student roles for this college.</Alert> :
      <Paper shadow="sm" radius="md" style={{ overflowX: 'auto' }}>
        <Table miw={800} withColumnBorders highlightOnHover ta="center" verticalSpacing="sm">
          <Table.Thead bg="#f8f9fa">
            <Table.Tr><Table.Th ta="center" miw={155} rowSpan={2}>Student</Table.Th>
              {assessments.map((a, i) => <Table.Th key={a.id} ta="center" colSpan={Math.max(1, sheets[i].outcomes.length)}>
                <Button variant="subtle" title="View LO Scores" onClick={() => setEdit(a.id)}>{a.assessmentName}</Button>
                <Group gap={6} justify="center"><Badge color="blue">{a.weight}%</Badge><Badge color="gray" tt="none">Max Score: {a.score}</Badge></Group>
              </Table.Th>)}
              <Table.Th rowSpan={2} ta="center" miw={140}>Overall Score</Table.Th>
              <Table.Th rowSpan={2} ta="center" miw={240}>LO Overview &amp; Actions</Table.Th>
            </Table.Tr>
            <Table.Tr>{sheets.map((sheet, i) => <Fragment key={assessments[i].id}>
              {sheet.outcomes.length ? sheet.outcomes.map(o => <Table.Th key={o.id} ta="center" miw={122}>{o.name}<Text size="xs" c="dimmed">Max: {o.maximum}</Text></Table.Th>) : <Table.Th>No outcomes</Table.Th>}
            </Fragment>)}</Table.Tr>
          </Table.Thead>
          <Table.Tbody>{students.map(student => {
            const rows = records.map(map => map.get(student.studentId))
            const byOutcome = new Map<string, Mark[]>()
            const columns = sheets.map((sheet, i) => sheet.outcomes.map(o => {
              const history = rows[i]?.scores.filter(s => s.assessmentLearningOutcomeId === o.id) ?? []
              const active = history.find(s => s.isActive)
              const mark: Mark = { ...o, assessment: sheet.assessmentName, score: active?.score, retake: !!active?.isRetake,
                absent: rows[i]?.status === 'NotAttended', history: history.filter(s => !s.isActive).map(s => s.score) }
              if (o.maximum > 0) byOutcome.set(o.loId, [...(byOutcome.get(o.loId) ?? []), mark])
              return mark
            }))
            const { total, maximum, complete, eligible, successful, status } = courseResult(group.expectedAssessmentCount,
              assessments.map((a, i) => ({ absent: rows[i]?.status === 'NotAttended', original: rows[i]?.totalScore,
                maximum: a.score, outcomes: columns[i] })))
            return <Table.Tr key={student.studentId}>
              <Table.Td><Text fw={600}>{student.firstName} {student.lastName}</Text><Text size="sm" c="dimmed">{student.studentNo || student.email}</Text></Table.Td>
              {columns.map((marks, i) => <Fragment key={assessments[i].id}>
                {!marks.length ? <Table.Td>—</Table.Td> : rows[i]?.status === 'NotAttended' ?
                  <Table.Td colSpan={marks.length}><Badge color="orange" tt="none">N/A (Not Attended)</Badge></Table.Td>
                  : marks.map(m => <Table.Td key={m.id}><MarkCell mark={m} /></Table.Td>)}
              </Fragment>)}
              <Table.Td>{complete && maximum > 0 ? <Stack gap={4} align="center">
                <Text fw={700}>{total}/{maximum}</Text>
                <Text c={eligible ? 'green' : 'red'} fw={600}>{percentage(total, maximum)}</Text>
                <Badge color={successful ? 'green' : 'red'} tt="none">{status}</Badge>
              </Stack> : status}</Table.Td>
              <Table.Td><Stack gap="xs">{Array.from(byOutcome.entries()).sort((a,b) => a[1][0].name.localeCompare(b[1][0].name)).map(([id, marks]) => {
                const applicable = marks.filter(m => !m.absent)
                const missing = applicable.some(m => m.score == null)
                const failed = applicable.filter(m => m.score != null && !passed(m.score, m.maximum))
                const editable = applicable.filter(m => m.retake || failed.includes(m))
                const retake = applicable.some(m => m.retake)
                const ok = !failed.length
                return <Group key={id} gap="xs" wrap="nowrap">
                  <Text fw={600} size="sm">{marks[0].name}</Text>
                  <Badge color={!applicable.length || missing ? 'gray' : ok ? 'green' : 'red'} variant="light">
                    {!applicable.length ? 'N/A' : missing ? 'Pending' : (retake ? 'Retake ' : '') + (ok ? 'Passed' : 'Failed')}
                  </Badge>
                  {eligible && editable.length > 0 &&
                    <Button size="compact-xs" color="#198754" leftSection={<Icon name="redo" />} onClick={() => setDialog({ student, marks: editable })}>{retake ? 'Edit Result' : 'Enter Result'}</Button>}
                </Group>
              })}</Stack></Table.Td>
            </Table.Tr>
          })}</Table.Tbody>
        </Table>
      </Paper>}
    <Text size="sm" c="dimmed">Overall scores use original marks. Absent assessments are excluded. Each applicable outcome needs at least 50%.</Text>
    {edit && <Modal opened size="95%" title="LO Scores" onClose={() => reload()}>
      <ScoreSheet collegeId={collegeId} assessmentId={edit} onClose={() => reload()} />
    </Modal>}
    {dialog && <RetakeForm data={dialog} close={() => setDialog(undefined)} done={() => reload('Retake scores saved.')}
      url={base + '/offerings/' + encodeURIComponent(group.id) + '/results/students/' + encodeURIComponent(dialog.student.studentId) + '/retakes'} />}
  </>
}

function MarkCell({ mark }: { mark: Mark }) {
  if (!mark.maximum) return <>—</>
  if (mark.score == null) return <Text c="dimmed" size="sm">Pending</Text>
  const ok = passed(mark.score, mark.maximum)
  return <Paper p={6} bg={ok ? '#eaf7ef' : '#fff1f1'} c={ok ? '#146c43' : '#b02a37'}>
    <Text fw={700}>{mark.score}/{mark.maximum}</Text><Text size="sm">{percentage(mark.score, mark.maximum)}</Text>
    <Text fz={11} fw={700}>{mark.retake && 'RETAKE '}{ok ? 'PASSED' : 'FAILED'}</Text>
    {!!mark.history.length && <details><summary style={{ cursor: 'pointer', fontSize: 12 }}>History</summary>
      {mark.history.map((n,i) => <Text key={i} size="xs">{n}/{mark.maximum} ({percentage(n, mark.maximum)})</Text>)}
    </details>}
  </Paper>
}

function RetakeForm({ data, close, done, url }: { data: Retake; close: () => void; done: () => void; url: string }) {
  const [values, setValues] = useState<Record<string, string>>(() => Object.fromEntries(data.marks.map(m => [m.id, m.retake ? String(m.score) : ''])))
  const valid = data.marks.every(m => values[m.id]?.trim() && Number(values[m.id]) >= 0 && Number(values[m.id]) <= m.maximum)
  return <CourseDialog title={'Retake - ' + data.marks[0].name} action="Save Retake Scores" disabled={!valid} close={close}
    submit={async () => {
      await write(url, 'POST', { outcomeId: data.marks[0].loId, scores: data.marks.map(m => ({ mappingId: m.id, score: Number(values[m.id]) })) })
      done()
    }}>
    <Text fw={600}>{data.student.firstName} {data.student.lastName} · {data.student.studentNo || data.student.email}</Text>
    {data.marks.map(m => <Paper key={m.id} p="sm" withBorder>
      <Text fw={600}>{m.assessment}</Text>
      <Text size="sm">Current Score: {m.score}/{m.maximum} ({percentage(m.score!, m.maximum)})</Text>
      <TextInput mt="xs" label="Final Retake Score" type="number" placeholder="Enter new score" required min={0} max={m.maximum} step="0.01"
        value={values[m.id] ?? ''} onChange={e => setValues({ ...values, [m.id]: e.currentTarget.value })} />
    </Paper>)}
  </CourseDialog>
}
