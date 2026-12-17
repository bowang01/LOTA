import { Fragment, useEffect, useState } from 'react'
import { Alert, Button, Loader, Select, Stack, Table, Title } from '@mantine/core'
import AssessmentForm from './AssessmentForm'
import ScoreSheet, { type Sheet } from './ScoreSheet'

const titles = { assessments: 'Manage Assessments', scores: 'LO Scores', results: 'LO Results' }
type Props = { collegeId: string; tutor: boolean; section: keyof typeof titles }
type Offering = { id: string; courseId: string; courseCode: string; courseName: string; academicYear: number; trimesterNumber: number }
type Assessment = { id: string; assessmentName: string; weight: number; score: number }

async function read<T>(url: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(url, { signal, cache: 'no-store' })
  if (!response.ok) throw new Error('Unable to load records. Please check your access and try again.')
  return response.json()
}

// Each selector mounts a fresh child when its selection changes.
function useRecords<T>(url: string) {
  const [records, setRecords] = useState<T[]>()
  const [error, setError] = useState('')
  useEffect(() => {
    const abort = new AbortController()
    read<T[]>(url, abort.signal).then(setRecords).catch(e => {
      if (!abort.signal.aborted) setError(e.message)
    })
    return () => abort.abort()
  }, [url])
  return { records, error }
}

export default function OfferingWorkspace(props: Props) {
  const { collegeId, tutor, section } = props
  const { records, error } = useRecords<Offering>(`/api/colleges/${collegeId}/${tutor ? 'tutor' : 'workspace'}/offerings`)
  const [id, select] = useState<string | null>(null)
  const offering = records?.find(o => o.id === id)
  return <Stack>
    <Title order={2}>{titles[section]}</Title>
    {error ? <Alert color="red">{error}</Alert> : !records ? <Loader /> : !records.length ?
      <Alert>No course offerings available.</Alert> :
      <Select label="Course offering" placeholder="Select a course offering" searchable clearable
        value={id} onChange={select} data={records.map(o => ({ value: o.id,
          label: `${o.courseCode} — ${o.courseName} · ${o.academicYear} T${o.trimesterNumber}` }))} />}
    {offering && (section === 'assessments' ?
      <AssessmentForm key={id} collegeId={collegeId} courseId={offering.courseId} offeringId={offering.id}
        tutorMode={tutor} onClose={() => select(null)} /> :
      <Assessments key={id} {...props} offeringId={offering.id} />)}
  </Stack>
}

function Assessments({ collegeId, tutor, section, offeringId }: Props & { offeringId: string }) {
  const base = `/api/colleges/${collegeId}`
  const { records, error } = useRecords<Assessment>(`${base}/${tutor ? 'tutor/' : ''}offerings/${offeringId}/assessments`)
  const [id, select] = useState<string | null>(null)
  if (error) return <Alert color="red">{error}</Alert>
  if (!records) return <Loader />
  if (!records.length) return <Alert>No assessments for this offering.</Alert>
  if (id) return <ScoreSheet collegeId={collegeId} assessmentId={id} onClose={() => select(null)} />
  if (section === 'results') return <Results base={base} assessments={records} edit={select} />
  return <Select label="Assessment" placeholder="Select an assessment" searchable onChange={select}
    data={records.map(a => ({ value: a.id, label: a.assessmentName }))} />
}

function Results({ base, assessments, edit }: { base: string; assessments: Assessment[]; edit: (id: string) => void }) {
  const [sheets, setSheets] = useState<Sheet[]>()
  const [error, setError] = useState('')
  useEffect(() => {
    const abort = new AbortController()
    Promise.all(assessments.map(a => read<Sheet>(`${base}/assessments/${a.id}/scores`, abort.signal)))
      .then(setSheets).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, assessments])
  if (error) return <Alert color="red">{error}</Alert>
  if (!sheets) return <Loader />
  const students = sheets[0].students
  const maximum = assessments.reduce((sum, a) => sum + a.score, 0)
  const scores = sheets.map(s => new Map(s.scores.map(row => [row.studentId, row])))
  return <>
    <div>Students: {students.length} · Assessments: {assessments.length}</div>
    <Table.ScrollContainer minWidth={640}>
      <Table striped withColumnBorders bg="white">
        <Table.Thead>
          <Table.Tr>
            <Table.Th rowSpan={2}>Student</Table.Th>
            {assessments.map((a, i) => <Table.Th key={a.id} colSpan={sheets[i].outcomes.length + 1}>
              <Button variant="subtle" onClick={() => edit(a.id)}>{a.assessmentName} ({a.weight}%)</Button>
            </Table.Th>)}
            <Table.Th rowSpan={2}>Overall Score</Table.Th>
          </Table.Tr>
          <Table.Tr>{sheets.map((sheet, i) => <Fragment key={assessments[i].id}>
            {sheet.outcomes.map(lo => <Table.Th key={lo.id}>{lo.name} / {lo.maximum}</Table.Th>)}
            <Table.Th>Total / {assessments[i].score}</Table.Th>
          </Fragment>)}</Table.Tr>
        </Table.Thead>
        <Table.Tbody>{students.map(student => {
          const rows = scores.map(map => map.get(student.studentId))
          const total = rows.reduce((sum, row) => sum + (row?.totalScore ?? 0), 0)
          return <Table.Tr key={student.studentId}>
            <Table.Td>{student.firstName} {student.lastName}<br />{student.email}</Table.Td>
            {sheets.map((sheet, i) => <Fragment key={assessments[i].id}>
              {sheet.outcomes.map(lo => {
                const active = rows[i]?.scores.find(s => s.isActive && s.assessmentLearningOutcomeId === lo.id)
                return <Table.Td key={lo.id}>{active?.score ?? '—'}{active?.isRetake && ' (retake)'}</Table.Td>
              })}
              <Table.Td>{rows[i]?.totalScore ?? '—'}</Table.Td>
            </Fragment>)}
            <Table.Td>{rows.every(Boolean) ? `${Number(total.toFixed(2))} / ${maximum}` : 'Pending'}</Table.Td>
          </Table.Tr>
        })}</Table.Tbody>
      </Table>
    </Table.ScrollContainer>
    <small>Select an assessment to view or edit scores. Totals retain original marks after retakes.</small>
  </>
}
