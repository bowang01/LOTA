import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Group, Loader, Paper, Stack, Table, Tabs, Text, TextInput, Title } from '@mantine/core'
import { CourseDialog, Icon } from './CourseControls'
import { write } from './courseApi'
import type { AssessmentGroup } from './AssessmentManager'

export type Sheet = {
  assessmentName: string
  locked: boolean
  outcomes: { id: string; loId: string; name: string; maximum: number }[]
  students: { studentId: string; firstName: string; lastName: string; email: string; studentNo?: string }[]
  scores: { studentId: string; status?: string; totalScore: number; scores: { assessmentLearningOutcomeId: string; score: number; isRetake: boolean; isActive: boolean }[] }[]
}
type Props = { collegeId: string; assessmentId: string; group?: AssessmentGroup; onClose: () => void }
type Student = Sheet['students'][number]
type Outcome = Sheet['outcomes'][number]
type Drafts = Record<string, Record<string, string>>
type Dialog = { student: Student; outcome?: Outcome }
const studentName = (s: Student) => s.firstName + ' ' + s.lastName
const valid = (v: string, max: number) => v.trim() !== '' && Number(v) >= 0 && Number(v) <= max && Number(Number(v).toFixed(2)) === Number(v)

export default function ScoreSheet({ collegeId, assessmentId, group, onClose }: Props) {
  const [tab, setTab] = useState(() => {
    const last = group && sessionStorage.getItem('score-tab:' + collegeId + ':' + group.id)
    return group?.assessments.find(a => a.id === last)?.id ?? assessmentId
  })
  const [sheet, setSheet] = useState<Sheet>()
  const [drafts, setDrafts] = useState<Drafts>({})
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [dialog, setDialog] = useState<Dialog>()
  const [mark, setMark] = useState('')
  const [version, refresh] = useState(0)
  const base = '/api/colleges/' + encodeURIComponent(collegeId) + '/assessments/' + encodeURIComponent(tab) + '/scores'
  const dirty = Object.keys(drafts).length > 0
  useEffect(() => {
    if (!dirty) return
    function warn(e: BeforeUnloadEvent) { e.preventDefault() }
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty])
  useEffect(() => {
    const abort = new AbortController()
    fetch(base, { cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load the score sheet. Check your access and try again.'); return r.json() })
      .then(data => { if (!abort.signal.aborted) setSheet(data) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, version])
  function leave() { return !dirty || window.confirm('Discard unsaved scores?') }
  function switchTab(id: string | null) {
    if (!id || tab === id || !group || busy || !leave()) return
    setSheet(undefined)
    setDrafts({})
    setError('')
    setNotice('')
    setTab(id)
    sessionStorage.setItem('score-tab:' + collegeId + ':' + group.id, id)
  }
  const saved = new Map(sheet?.scores.map(row => [row.studentId, row]))
  const absent = (id: string) => saved.get(id)?.status === 'NotAttended'
  const locked = (id: string) => sheet?.locked || saved.get(id)?.scores.some(s => s.isRetake)
  function current(id: string, mapping: string) {
    return saved.get(id)?.scores.find(s => s.assessmentLearningOutcomeId === mapping && s.isActive)
  }
  function value(id: string, mapping: string) {
    return drafts[id]?.[mapping] ?? String(current(id, mapping)?.score ?? '')
  }
  function change(id: string, mapping: string, score: string) {
    setNotice('')
    setError('')
    setDrafts(prev => ({ ...prev, [id]: { ...prev[id], [mapping]: score } }))
  }
  function updated(ids: string[], message: string) {
    setDrafts(prev => {
      const next = { ...prev }
      for (const id of ids) delete next[id]
      return next
    })
    setSheet(undefined)
    setDialog(undefined)
    setNotice(message)
    setError('')
    refresh(n => n + 1)
  }
  const eligible = sheet?.students.filter(s => !locked(s.studentId) && !absent(s.studentId)) ?? []
  async function save(student?: Student) {
    if (!sheet || busy) return
    setNotice('')
    setError('')
    const rows = []
    for (const person of student ? [student] : eligible) {
      const id = person.studentId
      const scores = []
      for (const o of sheet.outcomes) {
        const v = value(id, o.id)
        if (!valid(v, o.maximum)) {
          setError(studentName(person) + ' — ' + o.name + ': enter a score from 0 to ' + o.maximum + ' with up to two decimal places.')
          return
        }
        scores.push({ mappingId: o.id, score: Number(v) })
      }
      if (student || drafts[id] || !saved.has(id)) rows.push({ studentId: id, scores })
    }
    if (!rows.length) { setNotice('No changes to save.'); return }
    setBusy(true)
    try {
      if (student) await write(base + '/students/' + encodeURIComponent(student.studentId), 'PUT', { scores: rows[0].scores })
      else await write(base + '/batch', 'PUT', { rows })
      updated(rows.map(r => r.studentId), student ? 'Scores saved.' : 'All scores saved.')
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save scores.') }
    finally { setBusy(false) }
  }
  async function confirm() {
    if (!dialog) return
    const id = dialog.student.studentId
    const url = base + '/students/' + encodeURIComponent(id)
    if (dialog.outcome) {
      await write(url + '/retakes', 'POST', { mappingId: dialog.outcome.id, score: Number(mark) })
      updated([id], 'Retake saved.')
    } else {
      await write(url + '/attendance', 'PUT', { notAttended: !absent(id) })
      updated([id], 'Attendance updated.')
    }
  }
  const attendanceAction = dialog && absent(dialog.student.studentId) ? 'Mark as Attended' : 'Mark as Not Attended'
  return <Stack gap="lg">
    <Group justify="space-between">
      {group && <div>
        <Title order={2} fz={32}><span style={{ color: '#0d6efd' }}><Icon name="star" /></span> LO Score</Title>
        <Text c="dimmed">{group.courseName} ({group.courseCode}) - Trimester {group.trimesterNumber} {group.academicYear}</Text>
      </div>}
      <Group>
        <Button variant="outline" color="gray" disabled={busy} leftSection={<Icon name="arrow-left" />} onClick={() => { if (leave()) onClose() }}>
          {group ? 'Back to List' : 'Close scores'}
        </Button>
        <Button color="#198754" leftSection={<Icon name="save" />} disabled={!eligible.length || !sheet?.outcomes.length} loading={busy} onClick={() => save()}>Save All Scores</Button>
      </Group>
    </Group>
    {group && <Paper shadow="sm" radius="md">
      <Title order={3} fz={20} p="md"><span style={{ color: '#0d6efd' }}><Icon name="clipboard-check" /></span> Assessments</Title>
      <Tabs value={tab} onChange={switchTab} color="#198754">
        <Tabs.List>{group.assessments.map(a => <Tabs.Tab key={a.id} value={a.id} disabled={busy} rightSection={<Badge color="dark" radius="sm">{a.score}</Badge>}>
          {a.assessmentName}
        </Tabs.Tab>)}</Tabs.List>
      </Tabs>
    </Paper>}
    {error && <Alert color="red">{error}</Alert>}
    {notice && <Alert color="green">{notice}</Alert>}
    {!sheet && !error && <Loader />}
    {dirty && <Text c="dimmed" size="sm">Unsaved scores. Save changes before entering a retake.</Text>}
    {sheet && <Paper shadow="sm" radius="md" style={{ overflow: 'hidden' }}>
      <Group p="md" justify="space-between">
        <Title order={3} fz={20}><span style={{ color: '#0d6efd' }}><Icon name="users" /></span> Students - {sheet.assessmentName}</Title>
        <Text c="dimmed" size="sm">Total Students: {sheet.students.length} | Learning Outcomes: {sheet.outcomes.length}</Text>
      </Group>
      {sheet.locked && <Alert color="orange">This offering has retakes. Original scores and attendance are locked for tutors.</Alert>}
      {!sheet.students.length ? <Alert>No active students found. Check enrolments and Student roles for this college.</Alert>
        : !sheet.outcomes.length ? <Alert>This assessment has no learning outcomes.</Alert> :
        <div style={{ overflowX: 'auto' }}>
          <Table highlightOnHover verticalSpacing="md" horizontalSpacing="sm" ta="center">
            <Table.Thead bg="#f8f9fa"><Table.Tr>
              <Table.Th ta="left" miw={200}>Student</Table.Th>
              {sheet.outcomes.map(o => <Table.Th ta="center" miw={130} key={o.id}>{o.name}<Text size="xs" c="dimmed">LO</Text><Text c="#0d6efd" fw={700} size="sm">{o.maximum}</Text></Table.Th>)}
              <Table.Th ta="center" miw={90}>Total</Table.Th>
              <Table.Th ta="center" miw={110}>Actions</Table.Th>
            </Table.Tr></Table.Thead>
            <Table.Tbody>{sheet.students.map(student => {
              const id = student.studentId
              const readOnly = busy || locked(id) || absent(id)
              const total = sheet.outcomes.reduce((sum, o) => sum + Math.round(Number(value(id, o.id)) * 100), 0) / 100
              return <Table.Tr key={id}>
                <Table.Td ta="left">
                  <Text fw={600}>{studentName(student)}</Text><Text size="sm" c="dimmed">{student.email}</Text>
                  {student.studentNo && <Text size="xs" c="dimmed">{student.studentNo}</Text>}
                  {absent(id) && <Badge color="orange" tt="none">Not Attended</Badge>}
                </Table.Td>
                {sheet.outcomes.map(o => {
                  const v = value(id, o.id)
                  const score = current(id, o.id)
                  const history = saved.get(id)?.scores.filter(s => s.assessmentLearningOutcomeId === o.id) ?? []
                  return <Table.Td key={o.id}>
                    <TextInput type="number" aria-label={studentName(student) + ' ' + o.name} min={0} max={o.maximum} step="0.01"
                      w={110} mx="auto" styles={{ input: { textAlign: 'center', height: 40, fontSize: 15 } }}
                      value={v} disabled={readOnly} error={v !== '' && !valid(v, o.maximum)}
                      onWheel={e => e.currentTarget.blur()} onChange={e => change(id, o.id, e.currentTarget.value)} />
                    {score?.isRetake && <details><summary style={{ cursor: 'pointer', color: '#995600' }}>Retake</summary>
                      {history.map((h, i) => <Text key={i} size="xs">{h.isRetake ? 'Retake' : 'Original'}: {h.score}{h.isActive ? ' (current)' : ''}</Text>)}
                    </details>}
                    {score && score.score * 2 < o.maximum && !absent(id) &&
                      <Button size="compact-xs" variant="subtle" disabled={busy || dirty} onClick={() => { setMark(''); setDialog({ student, outcome: o }) }}>Enter retake</Button>}
                  </Table.Td>
                })}
                <Table.Td><Text fw={700}>{absent(id) ? '—' : total.toFixed(2)}</Text></Table.Td>
                <Table.Td><Group justify="center" gap="xs" wrap="nowrap">
                  <ActionIcon variant="outline" aria-label={'Save scores for ' + studentName(student)} title="Save scores" disabled={readOnly} onClick={() => save(student)}><Icon name="save" /></ActionIcon>
                  <ActionIcon variant={absent(id) ? 'filled' : 'outline'} color="orange" disabled={busy || locked(id)}
                    aria-label={(absent(id) ? 'Mark as Attended' : 'Mark as Not Attended') + ' - ' + studentName(student)}
                    title={absent(id) ? 'Mark as Attended' : 'Mark as Not Attended'} onClick={() => setDialog({ student })}><Icon name="user-slash" /></ActionIcon>
                </Group></Table.Td>
              </Table.Tr>
            })}</Table.Tbody>
          </Table>
        </div>}
    </Paper>}
    {dialog && <CourseDialog title={dialog.outcome ? 'Enter retake' : attendanceAction} action={dialog.outcome ? 'Save retake' : attendanceAction}
      disabled={!!dialog.outcome && !valid(mark, dialog.outcome.maximum)} close={() => setDialog(undefined)} submit={confirm}>
      <Text fw={600}>{studentName(dialog.student)} — {sheet?.assessmentName}</Text>
      {dialog.outcome ? <>
        <Text>{dialog.outcome.name} · Maximum {dialog.outcome.maximum}. The original assessment total will be retained.</Text>
        <TextInput label="Retake score" required type="number" min={0} max={dialog.outcome.maximum} step="0.01" value={mark} onChange={e => setMark(e.currentTarget.value)} />
      </> : <Text>Saved scores will be retained. Any unsaved changes for this student will be discarded.</Text>}
    </CourseDialog>}
  </Stack>
}
