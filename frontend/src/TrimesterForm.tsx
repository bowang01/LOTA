import { apiFetch } from './api'
import { useState, type FormEvent } from 'react'
import { Alert, Button, Group, Modal, NativeSelect, SimpleGrid, Stack, Text } from '@mantine/core'
import type { Trimester } from './Trimesters'

export type Dialog = { mode: 'add' } | { mode: 'edit'; row: Trimester } | { mode: 'delete'; rows: Trimester[] }

type Props = {
  path: string
  collegeName: string
  dialog: Dialog
  onCancel: () => void
  onSaved: (message: string) => void
}

export default function TrimesterForm({ path, collegeName, dialog, onCancel, onSaved }: Props) {
  const editing = dialog.mode === 'edit' ? dialog.row : undefined
  const deleting = dialog.mode === 'delete' ? dialog.rows : null
  const [year, setYear] = useState(() => String(editing?.academicYear ?? new Date().getFullYear()))
  const [number, setNumber] = useState(String(editing?.trimesterNumber ?? ''))
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const title = deleting ? deleting.length > 1 ? 'Delete Selected Trimesters' : 'Delete Trimester'
    : editing ? 'Edit Trimester' : 'Add Trimester'
  const years = Array.from({ length: 11 }, (_, i) => String(2020 + i))
  if (editing && !years.includes(String(editing.academicYear))) years.push(String(editing.academicYear))

  async function save(event: FormEvent) {
    event.preventDefault()
    if (busy) return
    setError('')
    setBusy(true)
    try {
      const csrf = await apiFetch('/api/auth/csrf', { cache: 'no-store' })
      if (!csrf.ok) throw new Error('Unable to obtain a security token.')
      const { token } = await csrf.json()
      const suffix = deleting ? '/delete' : editing ? '/' + encodeURIComponent(editing.id) : ''
      const body = deleting ? { ids: deleting.map(row => row.id) } : { academicYear: Number(year), trimesterNumber: Number(number) }
      const response = await apiFetch(path + suffix, {
        method: editing ? 'PUT' : 'POST',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify(body),
      })
      if (!response.ok) {
        const result = await response.json().catch(() => null)
        throw new Error(result?.message ?? 'Unable to complete the operation. Refresh the list and try again.')
      }
      onSaved(deleting ? 'Selected trimesters deleted.' : editing ? 'Trimester updated.' : 'Trimester added.')
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Unable to complete the operation.')
      setBusy(false)
    }
  }

  return <Modal opened centered size={500} onClose={() => { if (!busy) onCancel() }}
    styles={{ header: { background: deleting ? '#dc3545' : '#198754', color: 'white' },
      title: { fontSize: 20 }, close: { color: 'white' }, body: { paddingTop: 18 } }}
    title={<><i aria-hidden="true" className={'fas fa-' + (deleting ? 'trash' : editing ? 'edit' : 'calendar-plus')} /> {title}</>}>
    <form onSubmit={save}><Stack>
      {error && <Alert color="red">{error}</Alert>}
      {deleting ? <>
        <Text>Delete {deleting.length} {deleting.length === 1 ? 'trimester' : 'trimesters'} from {collegeName}?</Text>
        <Text fw={600} mah={130} style={{ overflowY: 'auto' }}>
          {deleting.map(r => r.academicYear + ' T' + r.trimesterNumber).join(', ')}
        </Text>
        <Alert color="red" title="This cannot be undone">
          This permanently deletes all related course offerings, student enrolments, assessments,
          learning outcome mappings, assessment scores and LO scores, including retakes.
        </Alert>
      </> : <SimpleGrid cols={{ base: 1, xs: 2 }}>
        <NativeSelect label="Academic Year" required withAsterisk={false} data={years} value={year}
          onChange={e => setYear(e.currentTarget.value)} />
        <NativeSelect label="Trimester Number" required withAsterisk={false} value={number}
          onChange={e => setNumber(e.currentTarget.value)}
          data={[{ value: '', label: 'Select Trimester' }, ...['1','2','3'].map(value => ({ value, label: 'Trimester ' + value }))]} />
      </SimpleGrid>}
      <Group justify="flex-end" pt="md" style={{ borderTop: '1px solid #dee2e6' }}>
        <Button data-autofocus={deleting ? true : undefined} color="#6c757d" disabled={busy} type="button" onClick={onCancel}>Cancel</Button>
        <Button type="submit" loading={busy} color={deleting ? '#dc3545' : '#198754'}
          leftSection={<i aria-hidden="true" className={deleting ? 'fas fa-trash' : 'fas fa-save'} />}>
          {deleting ? 'Delete' : editing ? 'Update' : 'Add'}
        </Button>
      </Group>
    </Stack></form>
  </Modal>
}
