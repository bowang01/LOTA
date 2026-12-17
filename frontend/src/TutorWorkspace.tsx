import { useEffect, useState } from 'react'
import { Alert, Button, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from './ui'
import ScoreSheet from './ScoreSheet'
import AssessmentForm from './AssessmentForm'

type Offering = { id: string; courseId: string; courseCode: string; courseName: string; academicYear: number; trimesterNumber: number }
type Assessment = { id: string; assessmentName: string; assessmentTypeName: string; weight: number; score: number }
export default function TutorWorkspace({ collegeId }: { collegeId: string }) {
  const [offerings, setOfferings] = useState<Offering[]>([]); const [selected, setSelected] = useState<string>()
  const [assessments, setAssessments] = useState<Assessment[]>([]); const [scoreId, setScoreId] = useState<string>()
  const [manageId, setManageId] = useState<string>()
  const [error, setError] = useState(''); const [loading, setLoading] = useState(true)
  const base = `/api/colleges/${encodeURIComponent(collegeId)}/tutor`
  useEffect(() => {
    const abort = new AbortController()
    fetch(`${base}/offerings`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load your courses.'); return await r.json() as Offering[] })
      .then(setOfferings).catch(e => { if (!abort.signal.aborted) setError(e.message) })
      .finally(() => { if (!abort.signal.aborted) setLoading(false) })
    return () => abort.abort()
  }, [base])
  useEffect(() => {
    if (!selected) return
    const abort = new AbortController()
    fetch(`${base}/offerings/${encodeURIComponent(selected)}/assessments`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load assessments.'); return await r.json() as Assessment[] })
      .then(setAssessments).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, selected])
  return <Stack spacing={2}>
    <Typography variant="h5" component="h2">My teaching</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    {loading && <Typography>Loading courses...</Typography>}
    {!loading && offerings.length === 0 && !error && <Typography color="text.secondary">No assigned courses found.</Typography>}
    <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>Course</TableCell><TableCell>Year</TableCell><TableCell>Trimester</TableCell><TableCell>Action</TableCell></TableRow></TableHead>
      <TableBody>{offerings.map(o => <TableRow key={o.id}><TableCell>{o.courseCode} — {o.courseName}</TableCell><TableCell>{o.academicYear}</TableCell><TableCell>{o.trimesterNumber}</TableCell><TableCell><Button onClick={() => { setAssessments([]); setScoreId(undefined); setError(''); setSelected(o.id) }}>Assessments</Button><Button onClick={() => setManageId(o.id)}>Manage assessments</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>
    {selected && <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>Assessment</TableCell><TableCell>Type</TableCell><TableCell>Weight</TableCell><TableCell>Score</TableCell><TableCell>Action</TableCell></TableRow></TableHead>
      <TableBody>{assessments.map(a => <TableRow key={a.id}><TableCell>{a.assessmentName}</TableCell><TableCell>{a.assessmentTypeName}</TableCell><TableCell>{a.weight}%</TableCell><TableCell>{a.score}</TableCell><TableCell><Button onClick={() => setScoreId(a.id)}>Scores</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>}
    {scoreId && <ScoreSheet key={scoreId} collegeId={collegeId} assessmentId={scoreId} onClose={() => setScoreId(undefined)} />}
    {manageId && offerings.find(o => o.id === manageId) && <AssessmentForm key={manageId} collegeId={collegeId} offeringId={manageId} courseId={offerings.find(o => o.id === manageId)!.courseId} tutorMode onClose={() => setManageId(undefined)} />}
  </Stack>
}
