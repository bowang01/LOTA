import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Group, Loader, Paper, Stack, Table, Text, Title, UnstyledButton } from '@mantine/core'
import { CourseDialog, Icon, Search } from './CourseControls'
import { matches, useRecords, write } from './courseApi'
import AssessmentForm from './AssessmentForm'
import './assessments.css'

export type Assessment = {
  id: string; assessmentName: string; assessmentTypeName: string
  weight: number; score: number; hasScores: boolean
}
export type AssessmentGroup = {
  id: string; expectedAssessmentCount: number; courseId: string; courseCode: string; courseName: string; academicYear: number
  trimesterNumber: number; current: boolean; active: boolean; assessments: Assessment[]
}
type Dialog = { mode: 'edit' | 'view' | 'delete'; group: AssessmentGroup; item: Assessment } | { mode: 'add' }
type Props = { collegeId: string; tutor: boolean; offeringId?: string }

export default function AssessmentManager({ collegeId, tutor, offeringId }: Props) {
  const base = '/api/colleges/' + encodeURIComponent(collegeId)
  const params = new URLSearchParams({ tutor: String(tutor) })
  if (offeringId) params.set('offeringId', offeringId)
  const [version, refresh] = useState(0)
  const roster = useRecords<AssessmentGroup>(base + '/assessments/management?' + params, version)
  const [query, setQuery] = useState(() => offeringId ? '' : new URLSearchParams(location.search).get('searchTerm') ?? '')
  const [dialog, setDialog] = useState<Dialog>()
  const [notice, setNotice] = useState('')
  const [collapsed, setCollapsed] = useState<string[]>([])
  const available = roster.data.filter(g => offeringId || g.current)
  const groups = available.filter(g => (offeringId || g.active || g.assessments.length > 0) && matches(g.courseName + ' ' + g.courseCode, query))
  const count = groups.reduce((sum, g) => sum + g.assessments.length, 0)
  useEffect(() => {
    if (!offeringId && location.search) history.replaceState(null, '', location.pathname)
  }, [offeringId])
  function close() { setDialog(undefined) }
  function saved(message: string, id: string) {
    close()
    setNotice(message)
    setCollapsed(ids => ids.filter(key => key !== id))
    if (dialog?.mode === 'add') setQuery('')
    refresh(n => n + 1)
  }
  return <Stack gap="lg">
    <Group justify="space-between">
      {!offeringId && <Title order={2} fz={32}>Manage Assessments</Title>}
      <Button color="#198754" leftSection={<Icon name="plus" />} disabled={roster.loading || !available.some(g => g.active && g.assessments.length < g.expectedAssessmentCount)}
        onClick={() => setDialog({ mode: 'add' })}>Add Assessment</Button>
    </Group>
    {notice && <Alert withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    <Paper shadow="sm" radius="sm">
      <Group p="md" justify="space-between">
        <Group gap="xs">
          <Text c="#0d6efd" fz={20}><Icon name="clipboard-check" /></Text>
          <Title order={3} fz={20}>Assessment List</Title>
          {!roster.loading && <Badge color="#0d6efd" radius="sm" size="lg">{count}</Badge>}
          {query && <Badge color="cyan" radius="sm" tt="none">Filtered</Badge>}
        </Group>
        {!offeringId && <Search placeholder="course name or code..." value={query} change={setQuery} />}
      </Group>
      {roster.error ? <Alert color="red">{roster.error} <Button variant="subtle" onClick={() => refresh(n => n + 1)}>Retry</Button></Alert>
        : roster.loading ? <Group justify="center" p="xl"><Loader /></Group>
        : !groups.length ? <Stack align="center" py="xl" c="dimmed" gap="xs">
          <Text fz={32}><Icon name="clipboard-check" /></Text>
          <Text>No assessments found{query && ' for the specified search term'}</Text>
          {query ? <Button variant="subtle" onClick={() => setQuery('')}>Clear filters</Button>
            : <Text size="sm">{!available.some(g => g.active) ? 'No active course offerings available in the current trimester.' : 'Click “Add Assessment” to create the first assessment.'}</Text>}
        </Stack> :
        <Stack gap="lg" px="md" pb="md">{groups.map(group => {
          const open = !collapsed.includes(group.id)
          return <div className="assessment-section" key={group.id}>
            <UnstyledButton className="assessment-course" aria-expanded={open} aria-controls={'table-' + group.id}
              onClick={() => setCollapsed(ids => open ? [...ids, group.id] : ids.filter(id => id !== group.id))}>
              <span><Icon name={open ? 'chevron-down' : 'chevron-right'} /> <Icon name="book" /></span>
              <strong>{group.courseName}</strong><small>{group.courseCode}</small> <Badge tt="none">{group.assessments.length} / {group.expectedAssessmentCount} assessments</Badge>
              <span><Icon name="calendar-alt" /> <Badge color="#0dcaf0" radius="sm">{group.academicYear} - T {group.trimesterNumber}</Badge></span>
            </UnstyledButton>
            <div className="assessment-table" id={'table-' + group.id} hidden={!open}>
              <Table highlightOnHover verticalSpacing="sm" horizontalSpacing="md">
                <Table.Thead bg="#f8f9fa"><Table.Tr>
                  <Table.Th>Assessment Name</Table.Th><Table.Th>Type</Table.Th><Table.Th>Weight</Table.Th><Table.Th>Actions</Table.Th>
                </Table.Tr></Table.Thead>
                <Table.Tbody>
                  {group.assessments.map(item => {
                    const editLock = !group.active ? 'Inactive offering.' : ''
                    const deleteLock = item.hasScores ? 'Student scores have been recorded.' : editLock
                    return <Table.Tr key={item.id}>
                      <Table.Td><UnstyledButton fw={600} title="View Assessment" onClick={() => setDialog({ mode: 'view', group, item })}>
                        {item.assessmentName}
                      </UnstyledButton></Table.Td>
                      <Table.Td><Badge color="#0dcaf0" radius="sm" tt="none">{item.assessmentTypeName}</Badge></Table.Td>
                      <Table.Td><Badge color="#198754" radius="sm">{item.weight}%</Badge></Table.Td>
                      <Table.Td><ActionIcon.Group>
                        <ActionIcon color="#198754" disabled={!!editLock} title={editLock || 'Edit Assessment'} aria-label="Edit Assessment"
                          onClick={() => setDialog({ mode: 'edit', group, item })}><Icon name="edit" /></ActionIcon>
                        <ActionIcon color="#dc3545" disabled={!!deleteLock} title={deleteLock || 'Delete Assessment'} aria-label="Delete Assessment"
                          onClick={() => setDialog({ mode: 'delete', group, item })}><Icon name="trash" /></ActionIcon>
                        <ActionIcon component="a" color="#6610f2" title="LO Scores" aria-label="LO Scores"
                          href={'/' + (tutor ? 'tutor-scores' : 'scores') + '?' + new URLSearchParams({ offeringId: group.id, assessmentId: item.id })}><Icon name="chart-bar" /></ActionIcon>
                      </ActionIcon.Group>{deleteLock && <Text size="xs" c="dimmed">{deleteLock}</Text>}</Table.Td>
                    </Table.Tr>
                  })}
                  {!group.assessments.length && <Table.Tr><Table.Td colSpan={4}>No assessments found</Table.Td></Table.Tr>}
                </Table.Tbody>
              </Table>
            </div>
          </div>
        })}</Stack>}
    </Paper>
    {dialog && (dialog.mode === 'delete' ? <CourseDialog title="Delete Assessment" action="Delete" close={close}
        submit={async () => {
          await write(base + '/offerings/' + encodeURIComponent(dialog.group.id) + '/assessments/' + encodeURIComponent(dialog.item.id), 'DELETE')
          saved('Assessment deleted.', dialog.group.id)
        }}>
        <Text>Delete <strong>{dialog.item.assessmentName}</strong> from {dialog.group.courseCode} ({dialog.group.academicYear} T{dialog.group.trimesterNumber})?</Text>
        <Alert color="orange">This also removes the assessment’s learning outcome mappings. This cannot be undone.</Alert>
      </CourseDialog>
      : <AssessmentForm base={base} tutor={tutor} groups={available}
        group={dialog.mode === 'add' ? (offeringId ? roster.data[0] : undefined) : dialog.group}
        item={dialog.mode === 'add' ? undefined : dialog.item} readOnly={dialog.mode === 'view'} close={close} saved={saved} />)}
  </Stack>
}
