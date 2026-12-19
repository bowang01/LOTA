import { apiFetch } from './api'
import { useEffect, useState } from 'react'
import { Alert, Button, Checkbox, Group, Loader, Paper, Select, SimpleGrid, Stack, Text, TextInput, Title } from '@mantine/core'
import { CourseDialog } from './CourseControls'
import { useRecords, write } from './courseApi'
import type { Assessment, AssessmentGroup } from './AssessmentManager'

type AssessmentType = { id: string; assessmentTypeName: string }
type Outcome = { id: string; loName: string; description: string }
type Detail = { name: string; typeId: string; weight: number; score: number; outcomes: { learningOutcomeId: string; score: number }[] }
type Props = {
  base: string; tutor: boolean; groups: AssessmentGroup[]; group?: AssessmentGroup; item?: Assessment; readOnly: boolean
  close: () => void; saved: (message: string, id: string) => void
}
const label = (g: AssessmentGroup) => g.courseCode + ' — ' + g.courseName + ' · ' + g.academicYear + ' T' + g.trimesterNumber
const units = (n: number) => Math.round(100 * n)

export default function AssessmentForm(props: Props) {
  const { base, group, item, close } = props
  const [detail, setDetail] = useState<Detail>()
  const [error, setError] = useState('')
  useEffect(() => {
    if (!item || !group) return
    const controller = new AbortController()
    apiFetch(base + '/offerings/' + encodeURIComponent(group.id) + '/assessments/' + encodeURIComponent(item.id),
      { cache: 'no-store', signal: controller.signal })
      .then(async response => {
        if (!response.ok) throw new Error('Unable to load this assessment. Refresh the list and try again.')
        return response.json()
      })
      .then(setDetail)
      .catch(e => { if (!controller.signal.aborted) setError(e.message) })
    return () => controller.abort()
  }, [base, group, item])

  if (item && !detail) return <CourseDialog action="" title="Assessment" close={close} submit={async () => {}}>
    {error ? <Alert color="red">{error}</Alert> : <Loader />}
  </CourseDialog>
  return <Editor {...props} detail={detail} />
}

function Editor({ base, tutor, groups, group, item, readOnly, detail, close, saved }: Props & { detail?: Detail }) {
  const [id, setId] = useState<string | null>(group?.id ?? null)
  const [name, setName] = useState(detail?.name ?? '')
  const [weight, setWeight] = useState(String(detail?.weight ?? ''))
  const [score, setScore] = useState(String(detail?.score ?? ''))
  const [typeId, setTypeId] = useState<string | null>(detail?.typeId ?? null)
  const [createdTypes, setCreatedTypes] = useState<AssessmentType[]>([])
  const [creating, setCreating] = useState(false)
  const [typeName, setTypeName] = useState('')
  const [scores, setScores] = useState<Record<string, string>>(() => Object.fromEntries(
    (detail?.outcomes ?? []).map(o => [o.learningOutcomeId, String(o.score)])))
  const chosen = groups.find(g => g.id === id)
  const lockedScores = !!item?.hasScores
  const types = useRecords<AssessmentType>(readOnly ? '' : base + '/assessment-types')
  const options = [...types.data, ...createdTypes]
  const path = chosen ? base + '/offerings/' + encodeURIComponent(chosen.id) + '/assessments' : ''
  const outcomes = useRecords<Outcome>(!chosen ? '' : tutor
    ? base + '/tutor/offerings/' + encodeURIComponent(chosen.id) + '/learning-outcomes'
    : base + '/courses/' + encodeURIComponent(chosen.courseId) + '/learning-outcomes')
  const entries = Object.entries(scores)
  const allocated = entries.reduce((total, [, amount]) => total + units(Number(amount)), 0)
  const remaining = 10000 - (chosen?.assessments ?? []).filter(a => a.id !== item?.id).reduce((sum, a) => sum + units(a.weight), 0)
  const maxLO = tutor ? 100 : 150
  const totalMismatch = !!score && units(Number(score)) !== allocated
  const stale = !!chosen && !outcomes.loading && entries.some(([key]) => !outcomes.data.some(lo => lo.id === key))
  const title = creating ? 'Create Assessment Type' : readOnly ? 'Assessment Details' : item ? 'Edit Assessment' : 'Add Assessment'

  function select(value: string | null) {
    if (value !== id) setScores({})
    setId(value)
  }
  function toggle(key: string) {
    setScores(previous => {
      const next = { ...previous }
      if (key in next) delete next[key]
      else next[key] = ''
      return next
    })
  }
  async function submit() {
    if (readOnly) return
    if (creating) {
      const response = await write(base + '/assessment-types', 'POST', { name: typeName.trim() })
      const type: AssessmentType = await response.json()
      setCreatedTypes(previous => [...previous, type])
      setTypeId(type.id)
      setTypeName('')
      setCreating(false)
      return
    }
    if (!chosen || !typeId || !name.trim()) throw new Error('Select a course and type and enter an assessment name.')
    if (units(Number(weight)) > remaining) throw new Error('Total assessment weight cannot exceed 100%.')
    if (!entries.length || entries.some(([, v]) => !v.trim())) throw new Error('Select at least one learning outcome and enter each score.')
    if (totalMismatch) throw new Error('Learning outcome scores must add up to the assessment score.')
    await write(path + (item ? '/' + encodeURIComponent(item.id) : ''), item ? 'PUT' : 'POST', {
      name: name.trim(), typeId, weight: Number(weight), score: Number(score),
      outcomes: entries.map(([learningOutcomeId, value]) => ({ learningOutcomeId, score: Number(value) })),
    })
    saved(item ? 'Assessment updated.' : 'Assessment added.', chosen.id)
  }
  return <CourseDialog key={creating ? 'type' : 'assessment'} wide={!creating} title={title}
    action={creating ? 'Create type' : readOnly ? '' : item ? 'Update' : 'Add'}
    disabled={creating ? !typeName.trim() : readOnly || !chosen || stale || outcomes.loading || !outcomes.data.length || !typeId}
    close={() => creating ? setCreating(false) : close()} submit={submit}>
    {creating ? <TextInput required label="New assessment type" maxLength={50} value={typeName} onChange={e => setTypeName(e.currentTarget.value)} />
      : <>
        {group ? <Paper p="sm" bg="gray.0">
          <Text size="sm" c="dimmed">Course Information</Text><Text fw={600}>{label(group)}</Text>
        </Paper> : <>
          <Select label={tutor ? 'Course Offering' : 'Course'} required searchable clearable placeholder="Select a Course Offering"
            data={groups.filter(g => g.active && (item || g.assessments.length < g.expectedAssessmentCount)).map(g => ({ value: g.id, label: label(g) }))}
            value={id} onChange={select} nothingFoundMessage="No matching course offerings" />
        </>}
        {readOnly && item ? <>
          <Title order={4}>Assessment Information</Title>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <Text>{name}</Text><Text>{item.assessmentTypeName}</Text>
            <Text>Weight {weight}%</Text><Text>Score {score}</Text>
          </SimpleGrid>
          {item.hasScores && <Alert color="blue">Student scores have been recorded. The total score and learning outcomes are locked, and this assessment cannot be deleted.</Alert>}
        </> : <>
          {types.error && <Alert color="red">{types.error}</Alert>}
          {lockedScores && <Alert color="blue">Student scores have been recorded. You can change the name, type and weight; the total score and learning outcomes are locked.</Alert>}
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label="Assessment Name" required maxLength={50} value={name} onChange={e => setName(e.currentTarget.value)} />
            <div>
              <Select label="Assessment Type" required placeholder="Select Type" value={typeId} onChange={setTypeId}
                data={options.map(type => ({ value: type.id, label: type.assessmentTypeName }))} />
              {!tutor && <Button type="button" size="compact-sm" variant="subtle" onClick={() => { setTypeName(''); setCreating(true) }}>Create assessment type</Button>}
            </div>
            <TextInput label="Weight (%)" type="number" required min="0.01" max="100" step="0.01" placeholder="e.g., 25.50" value={weight}
              onWheel={e => e.currentTarget.blur()} onChange={e => setWeight(e.currentTarget.value)}
              error={chosen && units(Number(weight)) > remaining ? 'Only ' + remaining / 100 + '% available.' : undefined} />
            <TextInput label="Score" required readOnly={lockedScores} type="number" min="0.01" max="999.99" step="0.01" placeholder="e.g., 100.00" value={score}
              onWheel={e => e.currentTarget.blur()} onChange={e => setScore(e.currentTarget.value)} />
          </SimpleGrid>
        </>}
        <Group justify="space-between">
          <Title order={4}>Learning Outcomes</Title>
          {chosen && <Text size="sm" c={totalMismatch ? 'red' : 'green'}>Allocated {allocated / 100} / {score || 0}</Text>}
        </Group>
        {!chosen ? <Text c="dimmed">Select a course offering to load its learning outcomes.</Text>
          : outcomes.loading ? <Loader /> : outcomes.error || stale ? <Alert color="red">{outcomes.error || 'Learning outcomes have changed. Reload this assessment.'}</Alert>
          : !outcomes.data.length ? <Alert color="orange">Add learning outcomes to this course before creating an assessment.</Alert>
          : <Stack gap="xs">
            {outcomes.data.filter(lo => !readOnly || lo.id in scores).map(lo => <Paper key={lo.id} withBorder p="sm">
              <Group wrap="nowrap" align="center">
                {readOnly ? <Text flex={1}>{lo.loName} — {lo.description}</Text>
                  : <Checkbox flex={1} disabled={lockedScores} label={lo.loName} description={lo.description} checked={lo.id in scores} onChange={() => toggle(lo.id)} />}
                {lo.id in scores && (readOnly ? <Text fw={600}>{scores[lo.id]}</Text>
                  : <TextInput required readOnly={lockedScores} w={104} aria-label={lo.loName + ' score'} placeholder="Score" type="number" min="0" max={lockedScores ? 150 : maxLO} step="0.01"
                    onWheel={e => e.currentTarget.blur()} value={scores[lo.id]} onChange={e => setScores({ ...scores, [lo.id]: e.currentTarget.value })} />)}
              </Group>
            </Paper>)}
          </Stack>}
      </>}
  </CourseDialog>
}
