import { lazy, Suspense, useCallback, useRef, useState } from 'react'
import { Alert, Drawer } from '@mantine/core'
import { useMediaQuery } from '@mantine/hooks'
import '@fortawesome/fontawesome-free/css/fontawesome.min.css'
import '@fortawesome/fontawesome-free/css/solid.min.css'
import CollegeMemberships, { type College } from './CollegeMemberships'
import Dashboard from './Dashboard'
import ChangePassword from './ChangePassword'
const schoolPages = ['colleges', 'college-admins']
const SchoolWorkspace = lazy(() => import('./SchoolWorkspace'))
const StudentWorkspace = lazy(() => import('./StudentWorkspace'))
const OfferingWorkspace = lazy(() => import('./OfferingWorkspace'))
const LOScores = lazy(() => import('./LOScores'))

type Props = {
  userId: string
  name: string
  superAdmin: boolean
  busy: boolean
  error: string
  logout: () => void
  hasPassword: boolean
  changePassword: (current: string, next: string) => Promise<void>
}

const MemberRoster = lazy(() => import('./MemberRoster'))
const Qualifications = lazy(() => import('./Qualifications'))
const AssessmentManager = lazy(() => import('./AssessmentManager'))
const linkedPages = ['change-password', 'trimesters', 'qualifications', 'tutors', 'students', 'courses', 'offerings', 'tutor-courses', 'assessments', 'tutor-assessments', 'scores', 'tutor-scores', 'results', 'tutor-results', 'student-results']
const Trimesters = lazy(() => import('./Trimesters'))
const roles = ['Admin', 'Tutor', 'Student']
const Courses = lazy(() => import('./Courses'))

export default function Portal({ userId, name, superAdmin, busy, error, logout, hasPassword, changePassword }: Props) {
  const initial = useRef(true)
  const [membershipLoaded, setMembershipLoaded] = useState(false)
  const roleKey = 'lota:role:' + userId + ':'
  const [college, setCollege] = useState<College>()
  const [role, setRole] = useState(superAdmin ? 'SuperAdmin' : '')
  const [section, setSection] = useState(() => {
    const page = location.pathname.slice(1)
    return page === 'change-password' || (superAdmin && schoolPages.includes(page)) ? page : 'dashboard'
  })
  const [previous, setPrevious] = useState({ section: 'dashboard', url: '/dashboard' })
  const [courseVisit, setCourseVisit] = useState(0)
  const [open, setOpen] = useState(false)
  const [programs, setPrograms] = useState(true)
  const [courses, setCourses] = useState(true)
  const [today] = useState(() => new Date().toLocaleDateString('en-NZ', { dateStyle: 'full' }))
  const mobile = useMediaQuery('(max-width: 991px)')
  const admin = role === 'Admin', tutor = role === 'Tutor'
  const available = roles.filter(r => college?.roles.includes(r))
  const navigate = useCallback((id: string) => {
    if (linkedPages.includes(id) || schoolPages.includes(id)) {
      if (location.pathname !== '/' + id) history.replaceState(null, '', '/' + id)
      if (id === 'trimesters' || id === 'qualifications') setPrograms(true)
    } else if (linkedPages.includes(location.pathname.slice(1)) || schoolPages.includes(location.pathname.slice(1))) {
      history.replaceState(null, '', '/dashboard')
    }
    setSection(id)
    if (['courses','offerings'].includes(id)) setCourses(true)
    setOpen(false)
    window.scrollTo(0, 0)
  }, [])
  const selectCollege = useCallback((next?: College) => {
    setMembershipLoaded(true)
    setCollege(next)
    const page = location.pathname.slice(1)
    const targetRole = page.startsWith('tutor-') ? 'Tutor' : page === 'student-results' ? 'Student' : 'Admin'
    const deepLink = initial.current && page !== 'change-password' && linkedPages.includes(page) && next?.roles.includes(targetRole)
    const remembered = next && sessionStorage.getItem(roleKey + next.id)
    const availableRoles = roles.filter(r => next?.roles.includes(r))
    const active = deepLink ? targetRole : availableRoles.find(r => r === remembered) ?? availableRoles[0] ?? ''
    setRole(active)
    if (next && active) sessionStorage.setItem(roleKey + next.id, active)
    initial.current = false
    if (page === 'change-password') setPrevious({ section: 'dashboard', url: '/dashboard' })
    navigate(page === 'change-password' || deepLink ? page : 'dashboard')
  }, [navigate, roleKey])

  function item(id: string, label: string, icon: string, color: string) {
    return <button className={section === id ? 'nav-item active' : 'nav-item'}
      aria-current={section === id ? 'page' : undefined} onClick={() => {
        if (id === 'change-password' && section !== id) setPrevious({ section, url: location.pathname + location.search })
        if (section === id && ['courses', 'tutor-courses', 'offerings'].includes(id)) {
          history.replaceState(null, '', '/' + id)
          setCourseVisit(n => n + 1)
        }
        navigate(id)
      }}>
      <i className={'fas fa-' + icon} style={{ color }} aria-hidden="true" />{label}
    </button>
  }
  const divider = <div className="nav-divider" />
  const menu = <nav aria-label="Navigation" className="portal-menu">
    {!mobile && <h2>Navigation</h2>}
    <hr />
    {item('dashboard', 'Dashboard', 'home', '#0d6efd')}
    {superAdmin && <>
      {divider}
      {item('colleges', 'Manage Colleges', 'university', '#198754')}
      {item('college-admins', 'College Administrators', 'user-shield', '#6610f2')}
    </>}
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
    {tutor && <>{divider}{item('tutor-courses','Manage Courses','book','#20c997')}</>}
    {(admin || tutor) && <>
      {divider}
      {item(tutor ? 'tutor-assessments' : 'assessments','Manage Assessments','file-alt','#dc3545')}
      {item(tutor ? 'tutor-scores' : 'scores','LO Scores',admin ? 'list' : 'chart-bar','#6610f2')}
      {item(tutor ? 'tutor-results' : 'results','LO Results','chart-line','#d63384')}
    </>}
    {role === 'Student' && <>{divider}{item('student-results','LO Results','chart-line','#d63384')}</>}
    {divider}
    {item('change-password','Change Password','shield-alt','#198754')}
  </nav>

  return <div className="portal">
    <header className="portal-header">
      {mobile && <button onClick={() => setOpen(true)} aria-expanded={open} aria-label="Toggle navigation"><i className="fas fa-bars" /></button>}
      <button className="portal-brand" onClick={() => navigate('dashboard')}>
        <img src="/image/logo.jpg" alt="" /> LOTA {role} Portal
      </button>
      <div className="portal-actions">
        {!superAdmin && <CollegeMemberships userId={userId} onSelect={selectCollege} />}
        {available.length > 1 && <label className="college-switcher">Role
          <select value={role} onChange={event => { if (college) sessionStorage.setItem(roleKey + college.id, event.target.value); setRole(event.target.value); navigate('dashboard') }}>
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
      {section === 'change-password' && <ChangePassword save={changePassword} hasPassword={hasPassword} onExit={() => {
        history.replaceState(null, '', previous.url)
        navigate(previous.section)
      }} />}
      {superAdmin && (section === 'dashboard' || schoolPages.includes(section)) &&
        <Suspense fallback="Loading school administration…">
          <SchoolWorkspace section={section} today={today} navigate={navigate} />
        </Suspense>}
      {section === 'dashboard' && membershipLoaded && !college && <Alert>No active college membership. Please contact your administrator.</Alert>}
      {section === 'dashboard' && college && !role && <Alert>No workspace role assigned. Please contact an administrator.</Alert>}
      {college && role && <>
        {section === 'dashboard' && <Dashboard college={{ ...college, roles: [role] }} userName={name}
          today={today} onNavigate={navigate} />}
        {admin && (section === 'students' || section === 'tutors') && <Suspense fallback="Loading list…"><MemberRoster role={section === 'students' ? 'Student' : 'Tutor'} collegeId={college.id} collegeName={college.name} /></Suspense>}
        {admin && section === 'qualifications' && <Suspense fallback="Loading qualifications…"><Qualifications collegeId={college.id} collegeName={college.name} /></Suspense>}
        {admin && section === 'trimesters' && <Suspense fallback="Loading trimesters…"><Trimesters collegeId={college.id} collegeName={college.name} /></Suspense>}
        {((admin && (section === 'courses' || section === 'offerings')) || (tutor && section === 'tutor-courses')) &&
          <Suspense fallback="Loading courses…"><Courses key={courseVisit} collegeId={college.id} tutor={tutor} offerings={section === 'offerings'} /></Suspense>}
        {role === 'Student' && section === 'student-results' &&
          <Suspense fallback="Loading results…"><StudentWorkspace collegeId={college.id} /></Suspense>}
        {((admin && section === 'assessments') || (tutor && section === 'tutor-assessments')) &&
          <Suspense fallback="Loading assessments…"><AssessmentManager collegeId={college.id} tutor={tutor} /></Suspense>}
        {((admin && section === 'scores') || (tutor && section === 'tutor-scores')) &&
          <Suspense fallback="Loading scores…"><LOScores collegeId={college.id} tutor={tutor} /></Suspense>}
        {((admin && section === 'results') || (tutor && section === 'tutor-results')) &&
          <Suspense fallback="Loading results…"><OfferingWorkspace collegeId={college.id} tutor={tutor} /></Suspense>}
      </>}
    </main>
  </div>
}
