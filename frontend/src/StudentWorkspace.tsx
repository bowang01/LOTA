import { apiFetch } from './api'
import { useEffect, useState } from 'react'
import { Alert, Badge, Group, Loader, Paper, Select, SimpleGrid, Stack, Table, Text, Title } from '@mantine/core'
import { Icon } from './CourseControls'
import { passed, percentage, courseResult } from './resultMath'

type Outcome = { loId: string; learningOutcome: string; score: number; maximum: number; isRetake: boolean }
type Assessment = {
  id: string; assessmentName: string; assessmentTypeName: string; weight: number; maximum: number
  result: { totalScore: number; status?: string } | null; outcomes: Outcome[]
}
type Offering = { expectedAssessmentCount: number; offeringId: string; courseCode: string; courseName: string; academicYear: number; trimesterNumber: number; assessments: Assessment[] }
type Results = { student: { firstName: string; lastName: string; email: string; studentNo: string }; offerings: Offering[] }
const term = (o: Offering) => 'Trimester ' + o.trimesterNumber + ' ' + o.academicYear
const absent = (a: Assessment) => a.result?.status === 'NotAttended'

export default function StudentWorkspace({ collegeId }: { collegeId: string }) {
  const [data, setData] = useState<Results>()
  const [error, setError] = useState('')
  const [selected, select] = useState<string | null>(null)
  const [id, setId] = useState<string | null>(() => new URLSearchParams(location.search).get('courseOfferingId'))
  useEffect(() => {
    const abort = new AbortController()
    apiFetch('/api/colleges/' + encodeURIComponent(collegeId) + '/student/results', { cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load results. Please try again later.'); return r.json() })
      .then(result => { if (!abort.signal.aborted) setData(result) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [collegeId])
  if (error) return <Alert color="red" title="Unable to Load Results">{error}</Alert>
  if (!data) return <Loader />
  const { student, offerings } = data
  const terms = Array.from(new Set(offerings.map(term)))
  const course = offerings.find(o => o.offeringId === id)
  const current = selected ?? (course ? term(course) : terms[0])
  function choose(value: string | null) {
    setId(value)
    history.replaceState(null, '', location.pathname + (value ? '?courseOfferingId=' + encodeURIComponent(value) : ''))
  }
  return <Stack gap="lg">
    <div>
      <Title order={2} fz={32}><span style={{ color: '#0d6efd' }}><Icon name="chart-line" /></span> My Learning Outcome Results</Title>
      <Text c="dimmed">View your academic performance and learning outcome achievements</Text>
    </div>
    <Paper shadow="sm" radius="md" style={{ overflow: 'hidden' }}>
      <Title order={3} fz={20} p="md" bg="#198754" c="white"><Icon name="user" /> Student Information</Title>
      <SimpleGrid cols={{ base: 1, md: 3 }} p="md" style={{ overflowWrap: 'anywhere' }}>
        <Text><strong>Name:</strong> {student.firstName} {student.lastName}</Text>
        <Text><strong>Student No:</strong> {student.studentNo || '—'}</Text>
        <Text><strong>Email:</strong> {student.email}</Text>
      </SimpleGrid>
    </Paper>
    {!offerings.length ? <Alert title="No Learning Outcome Results Found">You don't have any learning outcome results available at this time.</Alert> :
      <Paper shadow="sm" p="md" radius="md">
        <Title order={3} fz={20} mb="sm"><span style={{ color: '#0d6efd' }}><Icon name="filter" /></span> Select Course</Title>
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <Select label="Trimester" data={terms} value={current} allowDeselect={false} onChange={v => { select(v); choose(null) }} />
          <Select label="Course" clearable searchable placeholder="-- Select a Course --" value={course?.offeringId ?? null}
            onChange={choose} data={offerings.filter(o => term(o) === current).map(o => ({ value: o.offeringId, label: o.courseCode + ' - ' + o.courseName }))} />
        </SimpleGrid>
      </Paper>}
    {course && <Paper p="md" shadow="sm" radius="md">
      <Title order={3} fz={20}><span style={{ color: '#0d6efd' }}><Icon name="chart-line" /></span> Learning Outcome Results</Title>
      <Text fw={700} my="md">{course.courseCode} - {course.courseName}</Text>
      {!course.assessments.length ? <Alert>No assessments found for this course.</Alert> :
        <SimpleGrid cols={{ base: 1, lg: 2 }} style={{ alignItems: 'start' }}>
          {course.assessments.map(a => <Paper key={a.id} withBorder style={{ overflow: 'hidden' }}>
            <Group p="sm" bg="#198754" c="white" justify="space-between">
              <Text fw={700}>{a.assessmentName}</Text>
              <Text>{absent(a) ? 'N/A (Not Attended)' : a.result && a.outcomes.length ? 'Original: ' + a.result.totalScore + '/' + a.maximum : 'Pending'}</Text>
            </Group>
            <Text size="sm" p="sm" c="dimmed">{a.assessmentTypeName} · Weight {a.weight}%</Text>
            {!absent(a) && (!a.outcomes.length ? <Text p="sm">No scores available.</Text> :
              <div style={{ overflowX: 'auto' }}><Table highlightOnHover>
                <Table.Thead bg="#f8f9fa"><Table.Tr>
                  <Table.Th>Learning Outcome</Table.Th><Table.Th>Score</Table.Th><Table.Th>Percentage</Table.Th><Table.Th>Status</Table.Th>
                </Table.Tr></Table.Thead>
                <Table.Tbody>{a.outcomes.map(o => {
                  const ok = passed(o.score, o.maximum)
                  return <Table.Tr key={o.loId}>
                    <Table.Td>{o.learningOutcome} {o.isRetake && <Badge color="orange" tt="none">Retake</Badge>}</Table.Td>
                    <Table.Td>{o.score}/{o.maximum}</Table.Td>
                    <Table.Td><Badge color={!o.maximum ? 'gray' : o.score >= o.maximum * 0.8 ? 'green' : ok ? 'yellow' : 'red'}>{percentage(o.score, o.maximum)}</Badge></Table.Td>
                    <Table.Td>{!o.maximum ? '—' : <Text size="sm" c={ok ? 'green' : 'red'}>{ok ? 'Passed' : 'Failed'}</Text>}</Table.Td>
                  </Table.Tr>
                })}</Table.Tbody>
              </Table></div>)}
          </Paper>)}
          <Summary expected={course.expectedAssessmentCount} assessments={course.assessments} />
        </SimpleGrid>}
    </Paper>}
  </Stack>
}

function Summary({ assessments, expected }: { assessments: Assessment[]; expected: number }) {
  const { total, maximum, complete, successful, status } = courseResult(expected, assessments.map(a => ({
    absent: absent(a), original: a.result?.totalScore, maximum: a.maximum, outcomes: a.outcomes
  })))
  if (!complete) return <Alert>Overall score pending.</Alert>
  if (!maximum) return <Alert>Overall score N/A. No assessments attended.</Alert>
  if (!passed(total, maximum)) return <Alert color="red" title="Course Requires Attention">
    Your combined original marks are below 50% ({total}/{maximum}). Please contact your tutor for guidance.
  </Alert>
  const failed = new Map<string, { name: string; assessments: string[]; retake: boolean }>()
  for (const a of assessments) {
    if (absent(a)) continue
    for (const o of a.outcomes) {
      if (!o.maximum || passed(o.score, o.maximum)) continue
      const entry = failed.get(o.loId) ?? { name: o.learningOutcome, assessments: [], retake: false }
      entry.assessments.push(a.assessmentName)
      entry.retake ||= o.isRetake
      failed.set(o.loId, entry)
    }
  }
  return <>
    <Alert color={successful ? 'green' : 'orange'} title={status}>
      Original marks: {total}/{maximum} ({percentage(total, maximum)}). Absent assessments are excluded.
    </Alert>
    {!!failed.size && <Alert color="red" title="Learning Outcomes Below 50%">
      <Stack gap="sm">{Array.from(failed.entries()).map(([id, item]) => <div key={id}>
        <strong>{item.name}</strong> {item.retake && <Badge color="orange">Retake</Badge>}
        <Text size="sm">Failed in: {item.assessments.join(', ')}</Text>
      </div>)}
      <Text size="sm">Contact your tutor about these results.</Text></Stack>
    </Alert>}
  </>
}
