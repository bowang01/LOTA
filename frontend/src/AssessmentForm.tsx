import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, Checkbox, FormControl, FormControlLabel, InputLabel, MenuItem, Paper, Select, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from './ui'
import ScoreSheet from './ScoreSheet'

type AssessmentType = { id: string; assessmentTypeName: string }
type Outcome = { id: string; loName: string; description: string }
type Assessment = { id: string; assessmentName: string; assessmentTypeName: string; weight: number; score: number }
type AssessmentDetail = { id: string; name: string; typeId: string; weight: number; score: number; outcomes: { learningOutcomeId: string; score: number }[] }

export default function AssessmentForm({ collegeId, offeringId, courseId, onClose, tutorMode = false }: { collegeId: string; offeringId: string; courseId: string; onClose: () => void; tutorMode?: boolean }) {
  const [types, setTypes] = useState<AssessmentType[]>([]); const [outcomes, setOutcomes] = useState<Outcome[]>([]); const [assessments, setAssessments] = useState<Assessment[]>([])
  const [name, setName] = useState(''); const [typeId, setTypeId] = useState(''); const [typeName, setTypeName] = useState('')
  const [weight, setWeight] = useState(''); const [score, setScore] = useState(''); const [scores, setScores] = useState<Record<string, string>>({})
  const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const [scoreAssessmentId, setScoreAssessmentId] = useState<string>()
  const [editingId, setEditingId] = useState<string>()
  const [formOpen, setFormOpen] = useState(false)
  const [typeFormOpen, setTypeFormOpen] = useState(false)
  const base = `/api/colleges/${encodeURIComponent(collegeId)}`
  const assessmentsPath = `${base}/offerings/${encodeURIComponent(offeringId)}/assessments`
  const outcomesPath = tutorMode ? `${base}/tutor/offerings/${encodeURIComponent(offeringId)}/learning-outcomes` : `${base}/courses/${encodeURIComponent(courseId)}/learning-outcomes`
  const load = useCallback(async () => {
    const [typeResponse, outcomeResponse, assessmentResponse] = await Promise.all([`${base}/assessment-types`, outcomesPath, assessmentsPath].map(path => fetch(path, { credentials: 'same-origin', cache: 'no-store' })))
    if (!typeResponse.ok || !outcomeResponse.ok || !assessmentResponse.ok) throw new Error('Unable to load assessments.')
    setTypes(await typeResponse.json() as AssessmentType[]); setOutcomes(await outcomeResponse.json() as Outcome[]); setAssessments(await assessmentResponse.json() as Assessment[])
  }, [base, outcomesPath, assessmentsPath])
  useEffect(() => {
    const abort = new AbortController()
    Promise.all([`${base}/assessment-types`, outcomesPath, assessmentsPath].map(path => fetch(path, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal }).then(r => { if (!r.ok) throw new Error('Unable to load assessments.'); return r.json() })))
      .then(([typesData, outcomeData, assessmentData]) => { setTypes(typesData as AssessmentType[]); setOutcomes(outcomeData as Outcome[]); setAssessments(assessmentData as Assessment[]) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, outcomesPath, assessmentsPath])
  async function send(path: string, method: 'POST' | 'PUT' | 'DELETE', data?: object) {
    const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
    if (!csrf.ok) throw new Error('Unable to obtain a security token.')
    const { token } = await csrf.json() as { token: string }
    const response = await fetch(path, { method, credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: data ? JSON.stringify(data) : undefined })
    if (!response.ok) {
      const result = await response.json().catch(() => null) as { message?: string } | null
      throw new Error(result?.message ?? 'Unable to save assessment.')
    }
  }
  async function save(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try {
      const selected = Object.entries(scores).map(([learningOutcomeId, value]) => ({ learningOutcomeId, score: Number(value) }))
      if (!selected.length || Object.values(scores).some(value => value.trim() === '')) throw new Error('Enter a score for each selected learning outcome.')
      await send(`${assessmentsPath}${editingId ? `/${encodeURIComponent(editingId)}` : ''}`, editingId ? 'PUT' : 'POST', { name, typeId, weight: Number(weight), score: Number(score), outcomes: selected })
      setName(''); setTypeId(''); setWeight(''); setScore(''); setScores({}); setEditingId(undefined); setFormOpen(false); await load()
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save assessment.') }
    finally { setBusy(false) }
  }
  async function addType(event: FormEvent) {
    event.preventDefault(); setError(''); setBusy(true)
    try { await send(`${base}/assessment-types`, 'POST', { name: typeName }); setTypeName(''); setTypeFormOpen(false); await load() }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to create type.') }
    finally { setBusy(false) }
  }
  async function edit(id: string) {
    setError(''); setBusy(true)
    try {
      const response = await fetch(`${assessmentsPath}/${encodeURIComponent(id)}`, { credentials: 'same-origin', cache: 'no-store' })
      if (!response.ok) throw new Error('Unable to load assessment.')
      const detail = await response.json() as AssessmentDetail
      setEditingId(detail.id); setName(detail.name); setTypeId(detail.typeId); setWeight(String(detail.weight)); setScore(String(detail.score))
      setScores(Object.fromEntries(detail.outcomes.map(outcome => [outcome.learningOutcomeId, String(outcome.score)]))); setFormOpen(true)
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to load assessment.') }
    finally { setBusy(false) }
  }
  async function remove(id: string) {
    if (!window.confirm('Delete this assessment? Assessments with student scores cannot be deleted.')) return
    setError(''); setBusy(true)
    try { await send(`${assessmentsPath}/${encodeURIComponent(id)}`, 'DELETE'); if (editingId === id) setEditingId(undefined); await load() }
    catch (e) { setError(e instanceof Error ? e.message : 'Unable to delete assessment.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    <Typography variant="h6">Assessments</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    <TableContainer component={Paper} variant="outlined"><Table size="small"><TableHead><TableRow><TableCell>Name</TableCell><TableCell>Type</TableCell><TableCell>Weight %</TableCell><TableCell>Score</TableCell><TableCell>Action</TableCell></TableRow></TableHead><TableBody>{assessments.map(a => <TableRow key={a.id}><TableCell>{a.assessmentName}</TableCell><TableCell>{a.assessmentTypeName}</TableCell><TableCell>{a.weight}</TableCell><TableCell>{a.score}</TableCell><TableCell><Button onClick={() => setScoreAssessmentId(a.id)}>Scores</Button><Button disabled={busy} onClick={() => edit(a.id)}>Edit</Button><Button disabled={busy} onClick={() => remove(a.id)}>Delete</Button></TableCell></TableRow>)}</TableBody></Table></TableContainer>
    {scoreAssessmentId && <ScoreSheet key={scoreAssessmentId} collegeId={collegeId} assessmentId={scoreAssessmentId} onClose={() => setScoreAssessmentId(undefined)} />}
    {!formOpen && <div><Button variant="contained" onClick={() => { setEditingId(undefined); setName(''); setTypeId(''); setWeight(''); setScore(''); setScores({}); setFormOpen(true) }}>Create assessment</Button></div>}
    {formOpen && <><Typography variant="h6">{editingId ? 'Edit assessment' : 'Create assessment'}</Typography>
    <Stack component="form" spacing={2} onSubmit={save}>
      <TextField label="Name" required value={name} onChange={e => setName(e.target.value)} slotProps={{ htmlInput: { maxLength: 50 } }} />
      <FormControl required><InputLabel id="assessment-type">Type</InputLabel><Select labelId="assessment-type" label="Type" value={typeId} onChange={e => setTypeId(e.target.value)}>{types.map(t => <MenuItem key={t.id} value={t.id}>{t.assessmentTypeName}</MenuItem>)}</Select></FormControl>
      <TextField label="Weight %" type="number" required value={weight} onChange={e => setWeight(e.target.value)} slotProps={{ htmlInput: { min: 0, max: 100, step: 0.01 } }} />
      <TextField label="Total score" type="number" required value={score} onChange={e => setScore(e.target.value)} slotProps={{ htmlInput: { min: 0.01, max: 999.99, step: 0.01 } }} />
      <Typography variant="body2">Learning outcome scores must add up to the total score.</Typography>
      {outcomes.map(lo => <Stack key={lo.id} direction="row" spacing={2} sx={{ alignItems: 'center' }}>
        <FormControlLabel control={<Checkbox checked={lo.id in scores} onChange={e => setScores(current => { const next = { ...current }; if (e.target.checked) next[lo.id] = ''; else delete next[lo.id]; return next })} />} label={lo.loName} />
        {lo.id in scores && <TextField label="Score" type="number" required value={scores[lo.id]} onChange={e => setScores(current => ({ ...current, [lo.id]: e.target.value }))} slotProps={{ htmlInput: { min: 0, max: 999.99, step: 0.01 } }} />}
      </Stack>)}
      <Button type="submit" variant="contained" disabled={busy || !typeId || !outcomes.length}>{editingId ? 'Save assessment' : 'Create assessment'}</Button>
      <Button type="button" disabled={busy} onClick={() => { setFormOpen(false); setEditingId(undefined); setName(''); setTypeId(''); setWeight(''); setScore(''); setScores({}) }}>Cancel</Button>
    </Stack></>}
    {!tutorMode && !typeFormOpen && <div><Button variant="outlined" onClick={() => setTypeFormOpen(true)}>Create assessment type</Button></div>}
    {!tutorMode && typeFormOpen && <Stack component="form" spacing={2} onSubmit={addType}>
      <TextField label="New assessment type" required value={typeName} onChange={e => setTypeName(e.target.value)} slotProps={{ htmlInput: { maxLength: 50 } }} />
      <Button type="submit" variant="outlined" disabled={busy}>Create type</Button>
      <Button type="button" disabled={busy} onClick={() => { setTypeName(''); setTypeFormOpen(false) }}>Cancel</Button>
    </Stack>}
    <Button type="button" onClick={onClose}>Close assessments</Button>
  </Stack>
}
