import { useEffect, useState, type FormEvent } from 'react'
import { Alert, Box, Button, Checkbox, CircularProgress, Container, FormControlLabel, Link, Paper, Stack, TextField, Typography } from './ui'
import Portal from './Portal'

type Session = { displayName?: string; userId: string; userName: string | null; mustChangePassword: boolean; roles: string[] }
type State = { status: 'loading' | 'signedOut' | 'error' } | { status: 'signedIn'; session: Session }

async function getSession(signal?: AbortSignal): Promise<State> {
  const response = await fetch('/api/auth/me', { credentials: 'same-origin', signal })
  if (response.status === 401) return { status: 'signedOut' }
  if (!response.ok) throw new Error('Unable to check your session.')
  return { status: 'signedIn', session: await response.json() as Session }
}

async function post(path: string, body?: object): Promise<void> {
  const tokenResponse = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
  if (!tokenResponse.ok) throw new Error('Unable to start the request. Please try again.')
  const { token } = await tokenResponse.json() as { token: string }
  const response = await fetch(path, {
    method: 'POST', credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
    body: body ? JSON.stringify(body) : undefined,
  })
  if (!response.ok) {
    const error = await response.json().catch(() => null) as { message?: string } | null
    throw new Error(error?.message ?? 'Unable to complete the request. Please try again.')
  }
}

function App() {
  const [state, setState] = useState<State>({ status: 'loading' })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  useEffect(() => {
    const controller = new AbortController()
    getSession(controller.signal).then(setState).catch(() => { if (!controller.signal.aborted) setState({ status: 'error' }) })
    return () => controller.abort()
  }, [])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(''); setBusy(true)
    try {
      if (state.status === 'signedOut') {
        await post('/api/auth/login', { email, password, rememberMe })
      } else {
        await post('/api/auth/change-password', { currentPassword: password, newPassword })
      }
      setPassword(''); setNewPassword('')
      setState(await getSession())
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'Please try again.') }
    finally { setBusy(false) }
  }

  async function logout() {
    setError(''); setBusy(true)
    try { await post('/api/auth/logout'); setState({ status: 'signedOut' }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'Please try again.') }
    finally { setBusy(false) }
  }

  const changing = state.status === 'signedIn' && state.session.mustChangePassword
  if (state.status === 'signedIn' && !changing) {
    return <Portal superAdmin={state.session.roles.includes('SuperAdmin')}
      name={state.session.displayName || state.session.userName || state.session.userId}
      busy={busy} error={error} logout={logout}
      changePassword={(currentPassword, newPassword) => post('/api/auth/change-password', { currentPassword, newPassword })} />
  }
  return <div className="login-page">
  <Container component="main" maxWidth="sm" sx={{ py: { xs: 4, sm: 10 } }}>
    <Paper elevation={2} sx={{ p: { xs: 3, sm: 5 }, borderRadius: 3 }}>
      <Stack spacing={3}>
        {(state.status !== 'signedIn' || changing) && <div className="login-header"><img src="/image/logo.jpg" alt="LOTA Logo" /><h1>LOTA</h1><p>{changing ? 'Change your password' : 'Sign in to your account'}</p></div>}
        {state.status === 'loading' && <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}><CircularProgress size={20} /><Typography>Checking your session...</Typography></Stack>}
        {state.status === 'error' && <Alert severity="error">Unable to check your session. Please refresh the page.</Alert>}
        {(state.status === 'signedOut' || changing) && <Stack component="form" onSubmit={handleSubmit} spacing={2}>
          {state.status === 'signedOut' && <TextField label="Email" type="email" autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} required fullWidth />}
          <TextField label={changing ? 'Current password' : 'Password'} type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} required fullWidth />
          {changing && <TextField label="New password" type="password" autoComplete="new-password" value={newPassword} onChange={e => setNewPassword(e.target.value)} required fullWidth />}
          {state.status === 'signedOut' && <FormControlLabel control={<Checkbox checked={rememberMe} onChange={e => setRememberMe(e.target.checked)} />} label="Remember me" />}
          <Button disabled={busy} type="submit" variant="contained" size="large">{busy ? 'Please wait...' : changing ? 'Change password' : 'Sign in'}</Button>
        </Stack>}
        {changing && <Box><Button variant="outlined" type="button" disabled={busy} onClick={logout}>Sign out</Button></Box>}
        {state.status === 'signedOut' && <Link href="/Identity/Account/ForgotPassword">Forgot your password?</Link>}
        {error && <Alert severity="error">{error}</Alert>}
      </Stack>
    </Paper>
  </Container></div>
}
export default App
