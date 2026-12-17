import { useCallback, useState, type FormEvent } from 'react'
import { Alert, Button, Drawer, Paper, PasswordInput, Stack, Title } from '@mantine/core'
import { useMediaQuery } from '@mantine/hooks'
import '@fortawesome/fontawesome-free/css/fontawesome.min.css'
import '@fortawesome/fontawesome-free/css/solid.min.css'
import AdminWorkspace, { type Module } from './AdminWorkspace'
import CollegeMemberships, { type College } from './CollegeMemberships'
import SchoolWorkspace from './SchoolWorkspace'
import StudentWorkspace from './StudentWorkspace'
import TutorWorkspace from './TutorWorkspace'
import Dashboard from './Dashboard'
import OfferingWorkspace from './OfferingWorkspace'

type Props = {
  name: string
  superAdmin: boolean
  busy: boolean
  error: string
  logout: () => void
  changePassword: (current: string, next: string) => Promise<void>
}

function PasswordForm({ save }: { save: Props['changePassword'] }) {
  const [error, setError] = useState('')
  const [saved, setSaved] = useState(false)
  const [busy, setBusy] = useState(false)
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = event.currentTarget
    const data = new FormData(form)
    setSaved(false)
    if (data.get('next') !== data.get('confirm')) return setError('Passwords do not match.')
    setBusy(true)
    setError('')
    try {
      await save(String(data.get('current')), String(data.get('next')))
      form.reset()
      setSaved(true)
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Unable to change password.')
    } finally { setBusy(false) }
  }
  return <Paper p="lg" maw={520} shadow="sm">
    <form onSubmit={submit}><Stack>
      <Title order={2}>Change Password</Title>
      <PasswordInput label="Current password" name="current" autoComplete="current-password" required />
      <PasswordInput label="New password" name="next" autoComplete="new-password" required />
      <PasswordInput label="Confirm new password" name="confirm" autoComplete="new-password" required />
      {error && <Alert color="red">{error}</Alert>}
      {saved && <Alert>Password changed successfully.</Alert>}
      <Button type="submit" loading={busy}>Update password</Button>
    </Stack></form>
  </Paper>
}

const roles = ['Admin', 'Tutor', 'Student']
const modules: Module[] = ['courses','students','tutors','trimesters','qualifications','offerings']

export default function Portal({ name, superAdmin, busy, error, logout, changePassword }: Props) {
  const [college, setCollege] = useState<College>()
  const [role, setRole] = useState(superAdmin ? 'SuperAdmin' : '')
  const [section, setSection] = useState('dashboard')
  const [open, setOpen] = useState(false)
  const [programs, setPrograms] = useState(true)
  const [courses, setCourses] = useState(true)
  const [today] = useState(() => new Date().toLocaleDateString('en-NZ', { dateStyle: 'full' }))
  const mobile = useMediaQuery('(max-width: 991px)')
  const admin = role === 'Admin', tutor = role === 'Tutor'
  const available = roles.filter(r => college?.roles.includes(r))
  const navigate = useCallback((id: string) => {
    setSection(id)
    if (['trimesters','qualifications'].includes(id)) setPrograms(true)
    if (['courses','offerings'].includes(id)) setCourses(true)
    setOpen(false)
    window.scrollTo(0, 0)
  }, [])
  const selectCollege = useCallback((next?: College) => {
    setCollege(next)
    setRole(roles.find(r => next?.roles.includes(r)) ?? '')
    navigate('dashboard')
  }, [navigate])

  function item(id: string, label: string, icon: string, color: string) {
    return <button className={section === id ? 'nav-item active' : 'nav-item'}
      aria-current={section === id ? 'page' : undefined} onClick={() => navigate(id)}>
      <i className={'fas fa-' + icon} style={{ color }} aria-hidden="true" />{label}
    </button>
  }
  const divider = <div className="nav-divider" />
  const menu = <nav aria-label="Navigation" className="portal-menu">
    {!mobile && <h2>Navigation</h2>}
    <hr />
    {item('dashboard', 'Dashboard', 'home', '#0d6efd')}
    {admin && <>
      {divider}
      <button className="nav-item" aria-expanded={programs} aria-controls="programs" onClick={() => setPrograms(!programs)}>
        <i className="fas fa-cogs" style={{ color: '#6f42c1' }} aria-hidden="true" />Manage Programs
      </button>
      <div id="programs" hidden={!programs}>
        {item('trimesters','Manage Trimesters','calendar-week','#a78bfa')}
        {item('qualifications','Manage Qualifications','certificate','#a78bfa')}
      </div>
      {divider}
      {item('tutors','Manage Tutors','user-tie','#198754')}
      {item('students','Manage Students','graduation-cap','#fd7e14')}
      {divider}
      <button className="nav-item" aria-expanded={courses} aria-controls="courses" onClick={() => setCourses(!courses)}>
        <i className="fas fa-book" style={{ color: '#20c997' }} aria-hidden="true" />Manage Courses
      </button>
      <div id="courses" hidden={!courses}>
        {item('courses','Course Catalog','list','#5dd9c1')}
        {item('offerings','Course Offerings','chalkboard-teacher','#5dd9c1')}
      </div>
    </>}
    {tutor && <>{divider}{item('tutor','Manage Courses','book','#20c997')}</>}
    {(admin || tutor) && <>
      {divider}
      {item('assessments','Manage Assessments','file-alt','#dc3545')}
      {item('scores','LO Scores',admin ? 'list' : 'chart-bar','#6610f2')}
      {item('results','LO Results','chart-line','#d63384')}
    </>}
    {role === 'Student' && <>{divider}{item('student','LO Results','chart-line','#d63384')}</>}
    {divider}
    {item('password','Change Password','shield-alt','#198754')}
  </nav>

  return <div className="portal">
    <header className="portal-header">
      {mobile && <button onClick={() => setOpen(true)} aria-expanded={open} aria-label="Toggle navigation"><i className="fas fa-bars" /></button>}
      <button className="portal-brand" onClick={() => navigate('dashboard')}>
        <img src="/image/logo.jpg" alt="" /> LOTA {role} Portal
      </button>
      <div className="portal-actions">
        {!superAdmin && <CollegeMemberships onSelect={selectCollege} />}
        {available.length > 1 && <label className="college-switcher">Role
          <select value={role} onChange={event => { setRole(event.target.value); navigate('dashboard') }}>
            {available.map(r => <option key={r}>{r}</option>)}
          </select>
        </label>}
        <span className="greeting">Hi {name}!</span>
        <button onClick={logout} disabled={busy}><i className="fas fa-sign-out-alt" aria-hidden="true" /> Logout</button>
      </div>
    </header>
    {mobile ? <Drawer opened={open} onClose={() => setOpen(false)} title="Navigation" size={320}>{menu}</Drawer>
      : <aside className="portal-sidebar">{menu}</aside>}
    <main className="portal-main" key={[college?.id, role, section].join('/')}>
      {error && <Alert color="red">{error}</Alert>}
      {section === 'password' && <PasswordForm save={changePassword} />}
      {section === 'dashboard' && superAdmin && <SchoolWorkspace />}
      {section === 'dashboard' && college && !role && <Alert>No workspace role assigned. Please contact an administrator.</Alert>}
      {college && role && <>
        {section === 'dashboard' && <Dashboard college={{ ...college, roles: [role] }} userName={name}
          today={today} onNavigate={navigate} />}
        {admin && modules.includes(section as Module) && <AdminWorkspace collegeId={college.id} initialModule={section as Module} />}
        {tutor && section === 'tutor' && <TutorWorkspace collegeId={college.id} />}
        {role === 'Student' && section === 'student' && <StudentWorkspace collegeId={college.id} />}
        {(admin || tutor) && (section === 'assessments' || section === 'scores' || section === 'results') &&
          <OfferingWorkspace collegeId={college.id} tutor={tutor} section={section} />}
      </>}
    </main>
  </div>
}
