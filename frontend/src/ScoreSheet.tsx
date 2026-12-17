import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, FormControl, InputLabel, MenuItem, Select, Stack, TextField, Typography } from './ui'

export type Sheet = {
  assessmentName: string
  outcomes: { id: string; name: string; maximum: number }[]
  students: { studentId: string; firstName: string; lastName: string; email: string }[]
  scores: { studentId: string; totalScore: number; scores: { assessmentLearningOutcomeId: string; score: number; isRetake: boolean; isActive: boolean }[] }[]
}

export default function ScoreSheet({ collegeId, assessmentId, onClose }: { collegeId: string; assessmentId: string; onClose: () => void }) {
  const [sheet, setSheet] = useState<Sheet>(); const [studentId, setStudentId] = useState('')
  const [values, setValues] = useState<Record<string, string>>({}); const [error, setError] = useState(''); const [notice, setNotice] = useState(''); const [busy, setBusy] = useState(false)
  const [retakeValues, setRetakeValues] = useState<Record<string, string>>({})
  const [editingScores, setEditingScores] = useState(false)
  const [retakeId, setRetakeId] = useState<string>()
  const base = `/api/colleges/${encodeURIComponent(collegeId)}/assessments/${encodeURIComponent(assessmentId)}/scores`
  const load = useCallback(async () => {
    const response = await fetch(base, { credentials: 'same-origin', cache: 'no-store' })
    if (!response.ok) throw new Error('Unable to load score sheet.')
    setSheet(await response.json() as Sheet)
  }, [base])
  useEffect(() => {
    const abort = new AbortController()
    fetch(base, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })
      .then(async r => { if (!r.ok) throw new Error('Unable to load score sheet.'); return await r.json() as Sheet })
      .then(setSheet).catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base])
  function selectStudent(id: string) {
    setStudentId(id); setError(''); setNotice(''); setRetakeValues({}); setEditingScores(false); setRetakeId(undefined)
    const existing = sheet?.scores.find(s => s.studentId === id)
    setValues(Object.fromEntries((existing?.scores ?? []).filter(s => s.isActive).map(s => [s.assessmentLearningOutcomeId, String(s.score)])))
  }
  const hasRetake = sheet?.scores.some(s => s.studentId === studentId && s.scores.some(score => score.isRetake)) ?? false
  const savedScores = sheet?.scores.find(s => s.studentId === studentId)?.scores ?? []
  async function save(event: FormEvent) {
    event.preventDefault(); setError(''); setNotice(''); setBusy(true)
    try {
      if (!sheet || sheet.outcomes.some(o => !(o.id in values) || values[o.id].trim() === '')) throw new Error('Enter a score for every learning outcome.')
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`${base}/students/${encodeURIComponent(studentId)}`, {
        method: 'PUT', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ scores: sheet.outcomes.map(o => ({ mappingId: o.id, score: Number(values[o.id]) })) }),
      })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to save scores.')
      }
      await load(); setEditingScores(false); setNotice('Scores saved.')
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save scores.') }
    finally { setBusy(false) }
  }
  async function saveRetake(event: FormEvent, mappingId: string) {
    event.preventDefault(); setError(''); setNotice(''); setBusy(true)
    try {
      if (!(mappingId in retakeValues) || retakeValues[mappingId].trim() === '') throw new Error('Enter a retake score.')
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json() as { token: string }
      const response = await fetch(`${base}/students/${encodeURIComponent(studentId)}/retakes`, {
        method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ mappingId, score: Number(retakeValues[mappingId]) }),
      })
      if (!response.ok) {
        const result = await response.json().catch(() => null) as { message?: string } | null
        throw new Error(result?.message ?? 'Unable to save retake.')
      }
      setValues(current => ({ ...current, [mappingId]: retakeValues[mappingId] })); setRetakeValues({}); setRetakeId(undefined); await load(); setNotice('Retake saved; the previous score was retained in history.')
    } catch (e) { setError(e instanceof Error ? e.message : 'Unable to save retake.') }
    finally { setBusy(false) }
  }
  return <Stack spacing={2}>
    <Typography variant="h6">Scores{sheet ? ` — ${sheet.assessmentName}` : ''}</Typography>
    {error && <Alert severity="error">{error}</Alert>}{notice && <Alert severity="success">{notice}</Alert>}
    {sheet && <>
      <FormControl><InputLabel id="score-student">Student</InputLabel><Select labelId="score-student" label="Student" value={studentId} onChange={e => selectStudent(e.target.value)}>{sheet.students.map(s => <MenuItem key={s.studentId} value={s.studentId}>{s.firstName} {s.lastName} ({s.email})</MenuItem>)}</Select></FormControl>
      {studentId && hasRetake && <Alert severity="warning">Original scores cannot be edited after retakes are recorded.</Alert>}
      {studentId && !editingScores && !hasRetake && savedScores.filter(score => score.isActive).map(score => <Typography key={score.assessmentLearningOutcomeId} variant="body2">{sheet.outcomes.find(outcome => outcome.id === score.assessmentLearningOutcomeId)?.name ?? 'Learning outcome'}: {score.score} / {sheet.outcomes.find(outcome => outcome.id === score.assessmentLearningOutcomeId)?.maximum}</Typography>)}
      {studentId && !hasRetake && !editingScores && <div><Button variant="contained" onClick={() => setEditingScores(true)}>{savedScores.length ? 'Edit scores' : 'Enter scores'}</Button></div>}
      {studentId && !hasRetake && editingScores && <Stack component="form" spacing={2} onSubmit={save}>
        {sheet.outcomes.map(outcome => <TextField key={outcome.id} label={`${outcome.name} / ${outcome.maximum}`} type="number" required value={values[outcome.id] ?? ''} onChange={e => setValues(current => ({ ...current, [outcome.id]: e.target.value }))} slotProps={{ htmlInput: { min: 0, max: outcome.maximum, step: 0.01 } }} />)}
        <Button type="submit" variant="contained" disabled={busy || !sheet.outcomes.length}>Save scores</Button>
        <Button type="button" disabled={busy} onClick={() => { setEditingScores(false); setValues(Object.fromEntries(savedScores.filter(score => score.isActive).map(score => [score.assessmentLearningOutcomeId, String(score.score)]))) }}>Cancel</Button>
      </Stack>}
      {studentId && sheet.outcomes.filter(outcome => savedScores.some(score => score.assessmentLearningOutcomeId === outcome.id && score.isActive && score.score * 2 < outcome.maximum)).map(outcome => <Stack key={`retake-${outcome.id}`} spacing={2}>
        <Typography variant="subtitle1">Retake: {outcome.name} (current {savedScores.find(score => score.assessmentLearningOutcomeId === outcome.id && score.isActive)?.score} / {outcome.maximum})</Typography>
        {retakeId !== outcome.id && <div><Button variant="outlined" onClick={() => setRetakeId(outcome.id)}>Enter retake</Button></div>}
        {retakeId === outcome.id && <Stack component="form" spacing={2} onSubmit={event => saveRetake(event, outcome.id)}>
        <TextField label="Retake score" type="number" required value={retakeValues[outcome.id] ?? ''} onChange={e => setRetakeValues(current => ({ ...current, [outcome.id]: e.target.value }))} slotProps={{ htmlInput: { min: 0, max: outcome.maximum, step: 0.01 } }} />
        <Button type="submit" variant="outlined" disabled={busy}>Save retake</Button>
        <Button type="button" disabled={busy} onClick={() => { setRetakeId(undefined); setRetakeValues({}) }}>Cancel</Button>
        </Stack>}
      </Stack>)}
      {studentId && hasRetake && sheet.outcomes.map(outcome => <Stack key={`history-${outcome.id}`} spacing={0.5}>
        <Typography variant="subtitle2">{outcome.name} score history</Typography>
        {savedScores.filter(score => score.assessmentLearningOutcomeId === outcome.id).map((score, index) => <Typography key={index} variant="body2">{score.isRetake ? 'Retake' : 'Original'}: {score.score} / {outcome.maximum}{score.isActive ? ' (current)' : ''}</Typography>)}
      </Stack>)}
    </>}
    <Button type="button" onClick={onClose}>Close scores</Button>
  </Stack>
}
