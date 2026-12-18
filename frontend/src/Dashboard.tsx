import { useCallback, useEffect, useState } from 'react'
import { Alert, Button, Loader, Paper } from '@mantine/core'
import type { College } from './CollegeMemberships'

type Stats = { tutors: number; courses: number; students: number }
type Props = { college: College; today: string; userName: string; onNavigate: (section: string) => void }
type Action = { label: string; description: string; icon: string; color: string; section: string }

const adminActions: Action[] = [
  { label: 'Manage Tutors', description: 'Add and manage tutor information', icon: '♙', color: 'blue', section: 'tutors' },
  { label: 'Manage Courses', description: 'Create and manage course details', icon: '▤', color: 'green', section: 'courses' },
  { label: 'Manage Students', description: 'Manage student registrations and data', icon: '🎓', color: 'cyan', section: 'students' },
  { label: 'Manage Assessments', description: 'Create and manage assessments across courses', icon: '▧', color: 'orange', section: 'assessments' },
]
const tutorActions: Action[] = [
  { label: 'View My Courses', description: 'Access your assigned courses', icon: '▤', color: 'teal', section: 'tutor-courses' },
  { label: 'Manage Assessments', description: 'Create and track assessments in your assigned courses', icon: '▧', color: 'red', section: 'tutor-assessments' },
  { label: 'LO Scores', description: 'Select an assigned course and assessment to manage scores', icon: '▥', color: 'indigo', section: 'tutor-scores' },
  { label: 'LO Results', description: 'View course results and learning outcomes', icon: '↗', color: 'pink', section: 'tutor-results' },
]

function Actions({ actions, onNavigate }: { actions: Action[]; onNavigate: Props['onNavigate'] }) {
  return <Paper className="dashboard-panel" shadow="sm" radius="md">
    <h2>⚡ &nbsp; Quick Actions</h2>
    <div className="dashboard-actions">{actions.map(action => <button key={action.label} type="button" className={`dashboard-action action-${action.color}`} onClick={() => onNavigate(action.section)}>
      <span aria-hidden="true" className="dashboard-action-icon">{action.icon}</span><strong>{action.label}</strong><small>{action.description}</small>
    </button>)}</div>
  </Paper>
}

function AdminDashboard({ collegeId, onNavigate }: { collegeId: string; onNavigate: Props['onNavigate'] }) {
  const [stats, setStats] = useState<Stats>()
  const [error, setError] = useState('')
  const [revision, setRevision] = useState(0)
  const refresh = useCallback(() => setRevision(value => value + 1), [])
  useEffect(() => {
    const abort = new AbortController()
    async function load() {
      try {
        const base = `/api/colleges/${encodeURIComponent(collegeId)}/workspace`
        const responses = await Promise.all(['tutors', 'courses', 'students'].map(path => fetch(`${base}/${path}`, { credentials: 'same-origin', cache: 'no-store', signal: abort.signal })))
        if (responses.some(response => !response.ok)) throw new Error('Unable to load dashboard statistics.')
        const [tutors, courses, students] = await Promise.all(responses.map(response => response.json() as Promise<unknown>))
        if (!Array.isArray(tutors) || !Array.isArray(courses) || !Array.isArray(students)) throw new Error('Unable to load dashboard statistics.')
        if (!abort.signal.aborted) { setStats({ tutors: tutors.length, courses: courses.length, students: students.length }); setError('') }
      } catch (cause) { if (!abort.signal.aborted) setError(cause instanceof Error ? cause.message : 'Unable to load dashboard statistics.') }
    }
    void load()
    const timer = window.setInterval(load, 30000)
    return () => { abort.abort(); window.clearInterval(timer) }
  }, [collegeId, revision])
  const cards = [{ label: 'Total Tutors', key: 'tutors', color: 'blue', icon: '♙' }, { label: 'Total Courses', key: 'courses', color: 'green', icon: '▤' }, { label: 'Total Students', key: 'students', color: 'orange', icon: '🎓' }] as const
  return <>
    {error && <Alert color="red">{error} <Button variant="subtle" color="red" onClick={refresh}>Retry</Button></Alert>}
    <div className="dashboard-stats">{cards.map(card => <Paper key={card.key} className={`dashboard-stat stat-${card.color}`} shadow="sm" radius="md"><span className="dashboard-stat-icon" aria-hidden="true">{card.icon}</span><div><h2>{card.label}</h2><strong>{error ? '—' : stats ? stats[card.key] : <Loader size="sm" />}</strong></div></Paper>)}</div>
    <small className="dashboard-stat-note">Counts are for the selected college. Tutors and students include active members; courses include all college courses.</small>
    <Actions actions={adminActions} onNavigate={onNavigate} />
  </>
}

export default function Dashboard({ college, today, userName, onNavigate }: Props) {
  const admin = college.roles.includes('Admin'), tutor = college.roles.includes('Tutor'), student = college.roles.includes('Student')
  const title = admin ? 'Admin' : tutor ? 'Tutor' : 'Student'
  return <div className="dashboard">
    <div className="welcome-banner"><h1>Welcome to LOTA {title} Portal!</h1>{tutor && !admin && <p>Hello, {userName}!</p>}<p>Today is {today}</p></div>
    {admin && <AdminDashboard key={college.id} collegeId={college.id} onNavigate={onNavigate} />}
    {tutor && <><Paper className="dashboard-panel dashboard-about" shadow="sm" radius="md"><h2>About LOTA Tutor Portal</h2><p>Welcome to the Learning Outcome Tracking and Application (LOTA) system. This portal provides tools to manage your courses and assessments and track student learning outcomes.</p></Paper><Actions actions={tutorActions} onNavigate={onNavigate} /></>}
    {student && <Paper className="dashboard-panel dashboard-about" shadow="sm" radius="md"><h2>About LOTA Student Portal</h2><p>The LOTA (Learning Outcome Tracking and Application) Student Portal gives you access to your academic progress and learning outcome results.</p><Alert color="blue" title="Important: Course Pass Requirements"><p>To pass a course:</p><ul><li>All assessment scores combined must be at least 50% of the total possible marks; otherwise you need to resit the entire course.</li><li>Each learning outcome in every assessment must achieve at least 50%; otherwise you need to retake the failed learning outcomes.</li></ul></Alert><div className="dashboard-student-info"><div><h3>View Your Results</h3><p>Access your learning outcome results and track your academic progress across all enrolled courses.</p><Button variant="outline" onClick={() => onNavigate('student-results')}>View results</Button></div><div><h3>Track Progress</h3><p>Monitor your performance and identify areas for improvement in your learning journey.</p></div></div></Paper>}
  </div>
}
