import { useEffect, useState } from 'react'
import { Alert, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from './ui'

type Outcome = { learningOutcome: string; score: number; maximum: number; isRetake: boolean }
type Assessment = { id: string; assessmentName: string; assessmentTypeName: string; weight: number; maximum: number; outcomes: Outcome[] }
type Offering = { offeringId: string; courseCode: string; courseName: string; academicYear: number; trimesterNumber: number; assessments: Assessment[] }

export default function StudentWorkspace({ collegeId }: { collegeId: string }) {
  const [offerings, setOfferings] = useState<Offering[]>([]); const [error, setError] = useState(''); const [loading, setLoading] = useState(true)
  useEffect(() => {
    const abort = new AbortController()
    fetch(`/api/colleges/${encodeURIComponent(collegeId)}/student/results`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load results.'); return await r.json() as { offerings: Offering[] } })
      .then(data => setOfferings(data.offerings))
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
      .finally(() => { if (!abort.signal.aborted) setLoading(false) })
    return () => abort.abort()
  }, [collegeId])
  return <Stack spacing={2}>
    <Typography variant="h5" component="h2">My learning outcome results</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    {loading && <Typography>Loading results...</Typography>}
    {!loading && !error && offerings.length === 0 && <Typography color="text.secondary">No enrolled courses found.</Typography>}
    {offerings.map(offering => <Paper key={offering.offeringId} variant="outlined" sx={{ p: 2 }}><Stack spacing={2}>
      <Typography variant="h6">{offering.courseCode} — {offering.courseName}</Typography>
      <Typography variant="body2">{offering.academicYear}, trimester {offering.trimesterNumber}</Typography>
      {offering.assessments.length === 0 && <Typography color="text.secondary">No assessments available.</Typography>}
      {offering.assessments.map(assessment => <Stack key={assessment.id} spacing={1}>
        <Typography>{assessment.assessmentName} ({assessment.assessmentTypeName}, {assessment.weight}%)</Typography>
        {assessment.outcomes.length === 0 ? <Typography variant="body2" color="text.secondary">No scores available.</Typography> :
          <TableContainer><Table size="small"><TableHead><TableRow><TableCell>Learning outcome</TableCell><TableCell>Score</TableCell><TableCell>Attempt</TableCell></TableRow></TableHead>
            <TableBody>{assessment.outcomes.map((outcome, index) => <TableRow key={`${outcome.learningOutcome}-${index}`}><TableCell>{outcome.learningOutcome}</TableCell><TableCell>{outcome.score} / {outcome.maximum}</TableCell><TableCell>{outcome.isRetake ? 'Retake' : 'Original'}</TableCell></TableRow>)}</TableBody></Table></TableContainer>}
      </Stack>)}
    </Stack></Paper>)}
  </Stack>
}
