import { useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, Checkbox, CircularProgress, Container, FormControlLabel, Link, Paper, Stack, TextField, Typography } from './ui'
import Portal from './Portal'
import ChangePassword from './ChangePassword'
import HomePage from './HomePage'
import { apiFetch, inVisitorMode, setVisitorMode } from './api'

type Session = { hasPassword: boolean; displayName?: string; userId: string; userName: string | null; mustChangePassword: boolean; roles: string[] }
type State = { status: 'loading' | 'signedOut' | 'error' } | { status: 'signedIn'; session: Session }
type VisitorAccounts = { password: string; accounts: { role: string; email: string }[] }

function isDemoPage() {
  return location.pathname === '/demo' ||
    (location.pathname === '/login' && new URLSearchParams(location.search).get('visitor') === '1')
}

async function getSession(signal?: AbortSignal): Promise<State> {
  const response = await apiFetch('/api/auth/me', { credentials: 'same-origin', signal })
  if (response.status === 401) return { status: 'signedOut' }
  if (!response.ok) throw new Error('Unable to check your session.')
  return { status: 'signedIn', session: await response.json() as Session }
}

async function post(path: string, body?: object): Promise<void> {
  const tokenResponse = await apiFetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
  if (!tokenResponse.ok) throw new Error('Unable to start the request. Please try again.')
  const { token } = await tokenResponse.json() as { token: string }
  const response = await apiFetch(path, {
    method: 'POST', credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
    body: body ? JSON.stringify(body) : undefined,
  })
  if (!response.ok) {
    const error = await response.json().catch(() => null) as { message?: string } | null
    throw new Error(error?.message ?? 'Unable to complete the request. Please try again.')
  }
}

function Workspace() {
  const [state, setState] = useState<State>(() => ({ status: isDemoPage() ? 'signedOut' : 'loading' }))
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [notice, setNotice] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  const [visitor, setVisitor] = useState<VisitorAccounts | null>()
  const demoPage = isDemoPage()
  useEffect(() => {
    if (isDemoPage()) return
    if (location.pathname === '/login') setVisitorMode(false)
    const controller = new AbortController()
    getSession(controller.signal).then(session => {
      if (controller.signal.aborted) return
      if (session.status === 'signedOut' && inVisitorMode()) history.replaceState(null, '', '/demo')
      setState(session)
    }).catch(() => { if (!controller.signal.aborted) setState({ status: 'error' }) })
    return () => controller.abort()
  }, [])

  useEffect(() => {
    if (state.status === 'signedIn' && !state.session.mustChangePassword && (demoPage || location.pathname === '/login')) {
      history.replaceState(null, '', '/dashboard')
    }
  }, [state, demoPage])
  useEffect(() => {
    if (state.status !== 'signedOut' || !demoPage) return
    const controller = new AbortController()
    fetch('/api/visitor', { credentials: 'same-origin', signal: controller.signal })
      .then(response => response.ok ? response.json() as Promise<VisitorAccounts> : null)
      .then(setVisitor).catch(() => { if (!controller.signal.aborted) setVisitor(null) })
    return () => controller.abort()
  }, [state.status, demoPage])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(''); setBusy(true)
    try {
      setNotice('')
      setVisitorMode(false)
      await post('/api/auth/login', { email, password, rememberMe })
      setPassword('')
      setState(await getSession())
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'Please try again.') }
    finally { setBusy(false) }
  }

  async function enterVisitor(email: string) {
    if (!visitor) return
    setError(''); setBusy(true)
    setVisitorMode(true)
    try {
      await post('/api/auth/login', { email, password: visitor.password, rememberMe: false })
      setState(await getSession())
    } catch (cause) {
      setVisitorMode(false)
      setError(cause instanceof Error ? cause.message : 'Please try again.')
    } finally { setBusy(false) }
  }

  async function logout() {
    setError(''); setBusy(true)
    try {
      const returnPath = inVisitorMode() ? '/demo' : '/login'
      await post('/api/auth/logout')
      setVisitorMode(false)
      history.replaceState(null, '', returnPath)
      setState({ status: 'signedOut' })
    }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'Please try again.') }
    finally { setBusy(false) }
  }

  async function changePassword(currentPassword: string, newPassword: string) {
    await post('/api/auth/change-password', { currentPassword, newPassword })
    if (location.pathname === '/change-password') history.replaceState(null, '', '/login')
    setError('')
    setPassword('')
    setState({ status: 'loading' })
    try {
      const session = await getSession()
      if (session.status === 'signedOut') setNotice('Password changed successfully. Sign in with your new password.')
      setState(session)
    } catch { setState({ status: 'error' }) }
  }

  if (state.status === 'signedIn') {
    if (state.session.mustChangePassword) {
      return <main className="login-page">
        <div style={{ width: '100%', maxWidth: 660, padding: 20, borderRadius: 12, background: '#f8f9fa' }}>
          {error && <Alert severity="error">{error}</Alert>}
          <ChangePassword required save={changePassword} hasPassword={state.session.hasPassword} onExit={logout} exiting={busy} />
        </div>
      </main>
    }
    return <Portal userId={state.session.userId} superAdmin={state.session.roles.includes('SuperAdmin')}
      name={state.session.displayName || state.session.userName || state.session.userId}
      busy={busy} error={error} logout={logout}
      hasPassword={state.session.hasPassword} changePassword={changePassword} />
  }
  return <div className="login-page">
  <Container component="main" maxWidth="sm" sx={{ py: { xs: 4, sm: 10 } }}>
    <Paper elevation={2} sx={{ p: { xs: 3, sm: 5 }, borderRadius: 3 }}>
      <Stack spacing={3}>
        <a className="login-home-link" href="/"><span aria-hidden="true">&larr;</span> Back to home</a>
        <div className="login-header">
          <img src="/image/logo.jpg" alt="" />
          <h1>{demoPage ? 'Visitor experience' : 'LOTA'}</h1>
          <p>{demoPage ? 'Choose a role to explore LOTA with sample data.' : 'Sign in to your account'}</p>
        </div>
        {notice && <Alert severity="success">{notice}</Alert>}
        {(demoPage ? visitor === undefined : state.status === 'loading') &&
          <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
            <CircularProgress size={20} /><Typography>{demoPage ? 'Loading demo roles...' : 'Checking your session...'}</Typography>
          </Stack>}
        {state.status === 'error' && <Alert severity="error">Unable to check your session. Please refresh the page.</Alert>}
        {state.status === 'error' && inVisitorMode() && <Button onClick={() => { setVisitorMode(false); location.reload() }}>Return to sign in</Button>}
        {demoPage && visitor === null && <Alert severity="warning">The demo is currently unavailable.</Alert>}
        {demoPage && visitor && <div className="visitor-entry-roles" role="group" aria-label="Choose a role to sign in" aria-busy={busy}>
          {visitor.accounts.map(account => <Button key={account.email} type="button" disabled={busy}
            variant="outlined" onClick={() => void enterVisitor(account.email)}>{account.role}</Button>)}
        </div>}
        {!demoPage && state.status === 'signedOut' && <>
          <Stack component="form" onSubmit={handleSubmit} spacing={2}>
            <TextField label="Email" type="email" autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} required fullWidth />
            <TextField label="Password" type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} required fullWidth />
            <FormControlLabel control={<Checkbox checked={rememberMe} onChange={e => setRememberMe(e.target.checked)} />} label="Remember me" />
            <Button disabled={busy} type="submit" variant="contained" size="large">{busy ? 'Please wait...' : 'Sign in'}</Button>
          </Stack>
          <Link href="/Identity/Account/ForgotPassword">Forgot your password?</Link>
        </>}
        {error && <Alert severity="error">{error}</Alert>}
      </Stack>
    </Paper>
  </Container></div>
}

export default function App() {
  return location.pathname === '/' ? <HomePage /> : <Workspace />
}
