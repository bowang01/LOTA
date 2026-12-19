import { apiFetch } from './api'
import { useEffect, useState, type FormEvent } from 'react'
import { Alert, Button, Group, Modal, NativeSelect, SimpleGrid, Stack, Text, TextInput } from '@mantine/core'

type QualificationType = { id: string; qualificationTypeName: string }
export type Qualification = {
  id: string
  qualificationName: string
  qualificationTypeId: string | null
  qualificationType: string | null
  level: number
  isActive: boolean
}
export type Dialog = { mode: 'add' } | { mode: 'edit' | 'delete'; row: Qualification }
type Props = {
  base: string
  collegeName: string
  dialog: Dialog
  onCancel: () => void
  onSaved: (notice: string) => void
}

async function submit(path: string, method: string, body?: object) {
  const csrf = await apiFetch('/api/auth/csrf', { cache: 'no-store' })
  if (!csrf.ok) throw new Error('Unable to obtain a security token.')
  const { token } = await csrf.json()
  const response = await apiFetch(path, {
    method, headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    const result = await response.json().catch(() => null)
    throw new Error(result?.message ?? 'Unable to complete the operation. Refresh the list and try again.')
  }
  return response
}

export default function QualificationForm({ base, collegeName, dialog, onCancel, onSaved }: Props) {
  const row = dialog.mode === 'add' ? undefined : dialog.row
  const deleting = dialog.mode === 'delete'
  const [types, setTypes] = useState<QualificationType[]>([])
  const [name, setName] = useState(row?.qualificationName ?? '')
  const [typeId, setTypeId] = useState(row?.qualificationTypeId ?? '')
  const [level, setLevel] = useState(String(row?.level ?? ''))
  const [typeName, setTypeName] = useState('')
  const [addingType, setAddingType] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [loading, setLoading] = useState(!deleting)
  const title = deleting ? 'Delete Qualification' : row ? 'Edit Qualification' : 'Add Qualification'

  useEffect(() => {
    if (deleting) return
    const abort = new AbortController()
    apiFetch(base + '/qualification-types', { cache: 'no-store', signal: abort.signal })
      .then(response => {
        if (!response.ok) throw new Error('Unable to load qualification types.')
        return response.json()
      })
      .then(setTypes)
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
      .finally(() => { if (!abort.signal.aborted) setLoading(false) })
    return () => abort.abort()
  }, [base, deleting])

  function toggleType(open: boolean) {
    setError('')
    setTypeName('')
    setAddingType(open)
  }

  async function save(event: FormEvent) {
    event.preventDefault()
    if (busy) return
    setError('')
    setBusy(true)
    try {
      if (addingType) {
        const response = await submit(base + '/qualification-types', 'POST', { name: typeName.trim() })
        const created: QualificationType = await response.json()
        setTypes(current => [...current, created])
        setTypeId(created.id)
        toggleType(false)
        return
      }
      const url = base + '/qualifications' + (row ? '/' + encodeURIComponent(row.id) : '')
      if (deleting) {
        await submit(url, 'DELETE')
        onSaved('Qualification deleted.')
      } else {
        await submit(url, row ? 'PUT' : 'POST', { name: name.trim(), typeId, level: Number(level) })
        onSaved(row ? 'Qualification updated.' : 'Qualification added.')
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Unable to save qualification.')
    } finally { setBusy(false) }
  }

  return <Modal opened centered size={deleting ? 480 : 800} onClose={() => { if (!busy) onCancel() }}
    styles={{ header: { background: deleting ? '#dc3545' : '#198754', color: 'white' },
      title: { fontSize: 20 }, close: { color: 'white' }, body: { paddingTop: 18 } }}
    title={<><i aria-hidden="true" className={'fas fa-' + (deleting ? 'trash' : row ? 'edit' : 'plus')} /> {title}</>}>
    <form onSubmit={save}><Stack>
      {error && <Alert color="red">{error}</Alert>}
      {deleting ? <Text>Delete <strong>{row?.qualificationName}</strong> from {collegeName}? This cannot be undone.</Text>
        : addingType ? <TextInput label="Type name" required maxLength={50} value={typeName} onChange={e => setTypeName(e.currentTarget.value)} />
        : <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <TextInput label="Qualification Name" required maxLength={50} value={name} onChange={e => setName(e.currentTarget.value)} />
          <div>
            <NativeSelect label="Qualification Type" required disabled={loading} value={typeId} onChange={e => setTypeId(e.currentTarget.value)}
              data={[{ value: '', label: loading ? 'Loading types…' : 'Select Type' },
                ...types.map(t => ({ value: t.id, label: t.qualificationTypeName }))]} />
            <Button variant="subtle" size="compact-sm" mt={6} type="button" disabled={busy || loading} onClick={() => toggleType(true)}>
              Create qualification type
            </Button>
          </div>
          <NativeSelect label="Level" required value={level} onChange={e => setLevel(e.currentTarget.value)}
            data={[{ value: '', label: 'Select Level' },
              ...Array.from({ length: 10 }, (_, i) => ({ value: String(i + 1), label: 'Level ' + (i + 1) }))]} />
        </SimpleGrid>}
      <Group justify="flex-end" mt="md">
        <Button color="#6c757d" data-autofocus={deleting ? true : undefined} type="button" disabled={busy}
          onClick={() => addingType ? toggleType(false) : onCancel()}>Cancel</Button>
        <Button type="submit" color={deleting ? '#dc3545' : '#198754'} loading={busy}
          disabled={addingType ? !typeName.trim() : !deleting && (loading || !name.trim() || !types.some(t => t.id === typeId) || !level)}
          leftSection={<i aria-hidden="true" className={deleting ? 'fas fa-trash' : 'fas fa-save'} />}>
          {deleting ? 'Delete' : addingType ? 'Create type' : row ? 'Update' : 'Add'}
        </Button>
      </Group>
    </Stack></form>
  </Modal>
}
