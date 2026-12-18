import { useState } from 'react'
import { Alert, Badge, Button, Group, Loader, Paper, Select, SimpleGrid, Stack, Switch, Text, Title, UnstyledButton } from '@mantine/core'
import type { AssessmentGroup } from './AssessmentManager'
import { Icon } from './CourseControls'
import { useRecords } from './courseApi'
import ScoreSheet from './ScoreSheet'

export default function LOScores({ collegeId, tutor }: { collegeId: string; tutor: boolean }) {
  const courseLabel = tutor ? 'Course' : 'Course Offering'
  const roster = useRecords<AssessmentGroup>('/api/colleges/' + encodeURIComponent(collegeId) + '/assessments/management?tutor=' + tutor)
  const [params] = useState(() => new URLSearchParams(location.search))
  const [id, select] = useState<string | null>(params.get('offeringId') ?? params.get('courseOfferingId'))
  const [editing, edit] = useState(params.has('offeringId'))
  const [otherTerms, includeOtherTerms] = useState(!!id)
  const [expanded, expand] = useState(true)
  const group = roster.data.find(g => g.id === id)
  function choose(value: string | null) {
    select(value)
    edit(false)
    expand(true)
    history.replaceState(null, '', location.pathname + (value ? '?courseOfferingId=' + encodeURIComponent(value) : ''))
  }
  function manage(open: boolean) {
    edit(open)
    const query = id ? '?' + new URLSearchParams({ [open ? 'offeringId' : 'courseOfferingId']: id }) : ''
    history.replaceState(null, '', location.pathname + query)
  }
  if (editing && group && group.assessments.length) {
    const requested = new URLSearchParams(location.search).get('assessmentId')
    const assessment = group.assessments.find(a => a.id === requested)
    return <ScoreSheet collegeId={collegeId} assessmentId={assessment?.id ?? group.assessments[0].id} explicitAssessment={!!assessment}
      group={group} onTabChange={assessmentId => {
        history.replaceState(null, '', location.pathname + '?' + new URLSearchParams({ offeringId: group.id, assessmentId }))
      }} onClose={() => manage(false)} />
  }
  return <Stack gap="lg">
    <div><Title order={2} fz={32}><span style={{ color: '#0d6efd' }}><Icon name="star" /></span> LO Scores</Title>
      <Text c="dimmed">View and manage learning outcome scores for course offerings</Text>
    </div>
    <Paper shadow="sm" p="md" radius="md">
      <Title order={3} fz={20} mb="md"><span style={{ color: '#0d6efd' }}><Icon name="filter" /></span> Select {courseLabel}</Title>
      {roster.loading ? <Loader /> : roster.error ? <Alert color="red">{roster.error}</Alert> :
        <Select searchable clearable maw={560} label={courseLabel} placeholder="Type to search course code or name..."
          leftSection={<Icon name="search" />} nothingFoundMessage="No matching course offerings"
          value={group?.id ?? null} onChange={choose}
          data={roster.data.filter(g => otherTerms || g.current).map(g => ({ value: g.id, label: g.courseCode + ' - ' + g.courseName + ' (Trimester ' + g.trimesterNumber + ' ' + g.academicYear + ')' }))} />}
      {roster.data.some(g => !g.current) && <Switch mt="sm" label="Include other trimesters" checked={otherTerms}
        onChange={event => {
          includeOtherTerms(event.currentTarget.checked)
          if (!event.currentTarget.checked && !group?.current) choose(null)
        }} />}
    </Paper>
    {!roster.loading && !roster.error && (!group ?
      <Paper p="lg" ta="center" c="dimmed" shadow="sm">
        <Text fz={32}><Icon name="search" /></Text>
        <Title order={3} fz={20}>{id ? 'Course Offering Unavailable' : 'No ' + courseLabel + ' Selected'}</Title>
        <Text>{roster.data.length ? 'Select a course offering above to view its assessments.' : 'No course offerings available.'}</Text>
      </Paper> :
      <Paper shadow="sm" radius="md" style={{ overflow: 'hidden' }}>
        <Group bg="#198754" c="white" p="lg" justify="space-between">
          <UnstyledButton flex={1} aria-expanded={expanded} onClick={() => expand(!expanded)}>
            <Group wrap="nowrap"><Icon name={expanded ? 'chevron-down' : 'chevron-right'} /><Icon name="file-alt" />
              <div><Text fw={700} fz={24}>{group.courseName}</Text>
                <Text opacity={0.85}>{group.courseCode} - Trimester {group.trimesterNumber} {group.academicYear}</Text></div>
            </Group>
          </UnstyledButton>
          <Stack gap="xs" align="center"><Paper bg="#0dcaf0" c="white" px="md" py={4} ta="center">
            <Text fw={700}>{group.assessments.length}</Text><Text size="sm">Assessments</Text>
          </Paper>
          <Button variant="white" color="dark" size="sm" disabled={!group.assessments.length} leftSection={<Icon name="edit" />} onClick={() => manage(true)}>Manage Scores</Button></Stack>
        </Group>
        {expanded && <Stack p="md">
          <Title order={3} fz={20}><span style={{ color: '#0d6efd' }}><Icon name="clipboard-check" /></span> Assessments</Title>
          {!group.assessments.length && <Alert>No Assessments Found</Alert>}
          <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }}>
            {group.assessments.map(a => <Paper key={a.id} p="md" withBorder radius="md">
              <Group justify="space-between"><Text fw={600}>{a.assessmentName}</Text><Badge color="#198754">{a.score}</Badge></Group>
              <Text size="sm" c="dimmed" mt="xs"><Icon name="weight" /> Weight: {a.weight}%</Text>
              <Text size="sm" c="dimmed"><Icon name="tag" /> {a.assessmentTypeName}</Text>
            </Paper>)}
          </SimpleGrid>
        </Stack>}
      </Paper>)}
  </Stack>
}
