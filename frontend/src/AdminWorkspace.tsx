import { useEffect, useState } from 'react'
import { Modal } from '@mantine/core'
import { Alert, Box, Button, CircularProgress, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from './ui'
import CourseCreateForm, { type CourseToEdit } from './CourseCreateForm'
import MemberManagementForm from './MemberManagementForm'
import QualificationForm, { type QualificationToEdit } from './QualificationForm'
import TrimesterForm, { type TrimesterToEdit } from './TrimesterForm'
import OfferingForm, { type OfferingToEdit } from './OfferingForm'
import EnrolmentForm from './EnrolmentForm'
import LearningOutcomesForm from './LearningOutcomesForm'
import AssessmentForm from './AssessmentForm'

export type Module = 'courses' | 'students' | 'tutors' | 'trimesters' | 'qualifications' | 'offerings'
type Row = Record<string, unknown>

const modules: Record<Module, { title: string; columns: [string, string][] }> = {
  courses: { title: 'Courses', columns: [['courseCode', 'Code'], ['courseName', 'Course'], ['qualificationName', 'Qualification'], ['isActive', 'Active']] },
  students: { title: 'Students', columns: [['studentNo', 'Student number'], ['firstName', 'First name'], ['lastName', 'Last name'], ['email', 'Email'], ['isActive', 'Active']] },
  tutors: { title: 'Tutors', columns: [['tutorNo', 'Tutor number'], ['firstName', 'First name'], ['lastName', 'Last name'], ['email', 'Email'], ['isActive', 'Active']] },
  trimesters: { title: 'Active trimesters', columns: [['academicYear', 'Academic year'], ['trimesterNumber', 'Trimester'], ['isActive', 'Active']] },
  qualifications: { title: 'Qualifications', columns: [['qualificationName', 'Qualification'], ['qualificationType', 'Type'], ['level', 'Level'], ['isActive', 'Active']] },
  offerings: { title: 'Course offerings', columns: [['courseCode', 'Code'], ['courseName', 'Course'], ['academicYear', 'Year'], ['trimesterNumber', 'Trimester'], ['tutorName', 'Tutor'], ['isActive', 'Active']] },
}

function display(value: unknown): string {
  if (typeof value === 'boolean') return value ? 'Yes' : 'No'
  return value == null ? '—' : String(value)
}

export default function AdminWorkspace({ collegeId, initialModule = 'courses' }: { collegeId: string; initialModule?: Module }) {
  const selected = initialModule
  const [rows, setRows] = useState<Row[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [revision, setRevision] = useState(0)
  const [busy, setBusy] = useState(false)
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<CourseToEdit>()
  const [editingQualification, setEditingQualification] = useState<QualificationToEdit>()
  const [editingTrimester, setEditingTrimester] = useState<TrimesterToEdit>()
  const [editingOffering, setEditingOffering] = useState<OfferingToEdit>()
  const [enrolmentOfferingId, setEnrolmentOfferingId] = useState<string>()
  const [outcomeCourseId, setOutcomeCourseId] = useState<string>()
  const [assessmentOffering, setAssessmentOffering] = useState<OfferingToEdit>()

  useEffect(() => {
    const controller = new AbortController()
    fetch(`/api/colleges/${encodeURIComponent(collegeId)}/workspace/${selected}`, { credentials: 'same-origin', signal: controller.signal, cache: 'no-store' })
      .then(async response => {
        if (!response.ok) throw new Error(response.status === 401 ? 'Your session has expired. Please sign in again.' : 'Unable to load this data.')
        const result: unknown = await response.json()
        if (!Array.isArray(result)) throw new Error('Unexpected response from the server.')
        setRows(result as Row[])
      })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Unable to load this data.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [selected, collegeId, revision])

  const current = modules[selected]
  function closeForm() {
    setFormOpen(false); setEditing(undefined); setEditingQualification(undefined); setEditingTrimester(undefined); setEditingOffering(undefined)
  }
  function savedForm() { closeForm(); setLoading(true); setError(''); setRevision(n => n + 1) }
  async function removeRole(row: Row) {
    const role = selected === 'students' ? 'Student' : 'Tutor'
    if (!window.confirm(`Remove the ${role.toLowerCase()} role for ${display(row.firstName)} ${display(row.lastName)} in this college?`)) return
    setError(''); setBusy(true)
    try {
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`/api/colleges/${encodeURIComponent(collegeId)}/workspace/members/${encodeURIComponent(String(row.id))}/roles/${role}`, { method: 'DELETE', credentials: 'same-origin', headers: { 'X-CSRF-TOKEN': token } })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to remove role.')
      }
      setLoading(true); setRevision(n => n + 1)
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to remove role.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    <Box><Typography variant="h5" component="h2">Administrator workspace</Typography><Typography variant="body2" color="text.secondary">Browse existing records</Typography></Box>
    <Typography variant="h6" component="h3">{current.title}</Typography>
    <Box><Button variant="contained" onClick={() => { closeForm(); setFormOpen(true) }}>{selected === 'students' || selected === 'tutors' ? `Add ${selected === 'students' ? 'student' : 'tutor'}` : `Create ${selected === 'courses' ? 'course' : selected === 'qualifications' ? 'qualification' : selected === 'trimesters' ? 'trimester' : 'course offering'}`}</Button></Box>
    {loading && <CircularProgress size={24} aria-label="Loading records" />}
    {error && <Alert severity="error">{error}</Alert>}
    {!loading && !error && <TableContainer component={Paper} variant="outlined">
      <Table size="small"><TableHead><TableRow>{current.columns.map(([key, label]) => <TableCell key={key}>{label}</TableCell>)}<TableCell>Action</TableCell></TableRow></TableHead>
        <TableBody>{rows.map((row, index) => <TableRow key={String(row.id ?? index)}>{current.columns.map(([key]) => <TableCell key={key}>{display(row[key])}</TableCell>)}{selected === 'courses' && <TableCell><Button onClick={() => { setEditing(row as CourseToEdit); setFormOpen(true) }}>Edit</Button><Button onClick={() => setOutcomeCourseId(String(row.id))}>Learning outcomes</Button></TableCell>}{selected === 'qualifications' && <TableCell><Button onClick={() => { setEditingQualification(row as QualificationToEdit); setFormOpen(true) }}>Edit</Button></TableCell>}{selected === 'trimesters' && <TableCell><Button onClick={() => { setEditingTrimester(row as TrimesterToEdit); setFormOpen(true) }}>Edit</Button></TableCell>}{selected === 'offerings' && <TableCell><Button onClick={() => { setEditingOffering(row as OfferingToEdit); setFormOpen(true) }}>Edit</Button><Button onClick={() => setEnrolmentOfferingId(String(row.id))}>Students</Button><Button onClick={() => setAssessmentOffering(row as OfferingToEdit)}>Assessments</Button></TableCell>}{(selected === 'students' || selected === 'tutors') && <TableCell><Button disabled={busy} onClick={() => removeRole(row)}>Remove role</Button></TableCell>}</TableRow>)}</TableBody>
      </Table>
      {rows.length === 0 && <Typography sx={{ p: 2 }} color="text.secondary">No records found.</Typography>}
    </TableContainer>}
    <Modal opened={formOpen} onClose={closeForm} title={editing || editingQualification || editingTrimester || editingOffering ? 'Edit' : 'Add'} centered>
    {formOpen && selected === 'courses' && <CourseCreateForm key={`${collegeId}-${editing?.id ?? 'new'}`} collegeId={collegeId} editing={editing} onCancel={closeForm} onCreated={savedForm} />}
    {formOpen && selected === 'qualifications' && <QualificationForm key={`${collegeId}-${editingQualification?.id ?? 'new'}`} collegeId={collegeId} editing={editingQualification} onCancel={closeForm} onSaved={savedForm} />}
    {formOpen && selected === 'trimesters' && <TrimesterForm key={`${collegeId}-${editingTrimester?.id ?? 'new'}`} collegeId={collegeId} editing={editingTrimester} onCancel={closeForm} onSaved={savedForm} />}
    {formOpen && selected === 'offerings' && <OfferingForm key={`${collegeId}-${editingOffering?.id ?? 'new'}`} collegeId={collegeId} editing={editingOffering} onCancel={closeForm} onSaved={savedForm} />}
    {formOpen && (selected === 'students' || selected === 'tutors') && <MemberManagementForm key={`${collegeId}-${selected}`} collegeId={collegeId} role={selected === 'students' ? 'Student' : 'Tutor'} onSaved={savedForm} />}
    </Modal>
    {selected === 'courses' && outcomeCourseId && <LearningOutcomesForm key={`${collegeId}-${outcomeCourseId}`} collegeId={collegeId} courseId={outcomeCourseId} onClose={() => setOutcomeCourseId(undefined)} />}
    {selected === 'offerings' && enrolmentOfferingId && <EnrolmentForm key={`${collegeId}-${enrolmentOfferingId}`} collegeId={collegeId} offeringId={enrolmentOfferingId} onClose={() => setEnrolmentOfferingId(undefined)} />}
    {selected === 'offerings' && assessmentOffering && <AssessmentForm key={`${collegeId}-${assessmentOffering.id}`} collegeId={collegeId} offeringId={assessmentOffering.id} courseId={assessmentOffering.courseId} onClose={() => setAssessmentOffering(undefined)} />}
  </Stack>
}
