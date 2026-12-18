import { useState, type FormEvent } from 'react'
import { Alert, Button, Group, List, Paper, PasswordInput, Stack, Text, Title } from '@mantine/core'

type Props = {
  save: (current: string, next: string) => Promise<void>
  hasPassword: boolean
  required?: boolean
  onExit: () => void
  exiting?: boolean
}

export default function ChangePassword({ save, hasPassword, required, onExit, exiting }: Props) {
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)
  const busy = saving || exiting
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const data = new FormData(event.currentTarget)
    const current = String(data.get('current'))
    const next = String(data.get('next'))
    if (next !== data.get('confirm')) return setError('The new passwords do not match.')
    if (current === next) return setError('Choose a password different from your current password.')
    setSaving(true)
    setError('')
    try {
      await save(current, next)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Unable to change password.')
    } finally { setSaving(false) }
  }

  return <Stack gap="xl">
    <div>
      <Title order={2} fz={32} c="black"><i className="fas fa-key" aria-hidden="true" /> {required ? 'Change Password Required' : 'Change Password'}</Title>
      <Text c="dimmed">{required ? 'You must change your password before continuing' : 'Update your account password to keep your account secure'}</Text>
    </div>
    <Stack w="100%" maw={580} mx="auto" gap="lg">
      <Paper shadow="sm" radius="md" style={{ overflow: 'hidden' }}>
        <Title order={3} fz={20} fw={600} p="md" bg="#198754" c="white">
          <i className="fas fa-shield-alt" aria-hidden="true" /> {required ? 'Password Change Required' : 'Password Security'}
        </Title>
        <form onSubmit={submit}>
          <Stack p={{ base: 'md', sm: 'lg' }}>
            {hasPassword ? <>
              <PasswordInput label="Current Password" name="current" required autoComplete="current-password"
                placeholder="Please enter your current password." leftSection={<i className="fas fa-lock" aria-hidden="true" />} />
              <PasswordInput label="New Password" name="next" required autoComplete="new-password" minLength={6} maxLength={100}
                placeholder="Please enter your new password." leftSection={<i className="fas fa-key" aria-hidden="true" />} />
              <PasswordInput label="Confirm New Password" name="confirm" required autoComplete="new-password" minLength={6} maxLength={100}
                placeholder="Please confirm your new password." leftSection={<i className="fas fa-check-circle" aria-hidden="true" />} />
              {!required && <Text size="sm" c="dimmed">After updating your password, sign in again with your new password.</Text>}
            </> : <Text>Your account has no local password. Set one to sign in with your email.</Text>}
            {error && <Alert color="red" role="alert">{error}</Alert>}
            <Group justify="flex-end">
              <Button variant="outline" type="button" color="#198754" disabled={busy} onClick={onExit}
                leftSection={<i className={required ? 'fas fa-sign-out-alt' : 'fas fa-arrow-left'} aria-hidden="true" />}>
                {required ? 'Sign out' : 'Cancel'}
              </Button>
              {hasPassword ? <Button type="submit" color="#198754" loading={saving} disabled={exiting}
                leftSection={<i className="fas fa-save" aria-hidden="true" />}>
                {required ? 'Change Password & Continue' : 'Update Password'}
              </Button> : <Button component="a" color="#198754" href="/Identity/Account/Manage/SetPassword">Set Password</Button>}
            </Group>
          </Stack>
        </form>
      </Paper>
      <Alert title="Password Security Tips" icon={<i className="fas fa-info-circle" aria-hidden="true" />}
        bg="#e3f2fd" radius="md" style={{ borderLeft: '4px solid #2196f3' }}>
        <List size="sm" c="#1565c0" withPadding>
          <List.Item>Use 6 to 100 characters, including uppercase and lowercase letters, numbers and symbols.</List.Item>
          <List.Item>Avoid personal information and common words.</List.Item>
          <List.Item>Don't reuse passwords from other accounts.</List.Item>
        </List>
      </Alert>
    </Stack>
  </Stack>
}
