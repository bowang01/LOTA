import { useState, type FormEvent, type ReactNode } from 'react'
import { ActionIcon, Alert, Button, FileInput, Group, Modal, Pagination, Select, Stack, Text, TextInput } from '@mantine/core'
import { qualificationOptions, write, type Qualification, type Report } from './courseApi'
import { apiUrl } from './api'

export function Icon({ name }: { name: string }) {
  return <i aria-hidden="true" className={'fas fa-' + name} />
}

export function Search({ value, change, placeholder }: { value: string; change: (value: string) => void; placeholder: string }) {
  return <Group gap={0} wrap="nowrap" maw="100%">
    <TextInput aria-label={placeholder} placeholder={placeholder} leftSection={<Icon name="search" />}
      value={value} onChange={e => change(e.currentTarget.value)} />
    {value && <ActionIcon aria-label="Clear Search" title="Clear Search" color="red" variant="outline" size={36} onClick={() => change('')}><Icon name="times" /></ActionIcon>}
  </Group>
}

export function Pages({ count, page, change }: { count: number; page: number; change: (n: number) => void }) {
  if (!count) return null
  return <Group p="md" justify="space-between">
    <Text size="sm" c="dimmed">Showing {(page - 1) * 10 + 1} to {Math.min(page * 10, count)} of {count} results</Text>
    {count > 10 && <Pagination color="blue" size="sm" total={Math.ceil(count / 10)} value={page} onChange={change} />}
  </Group>
}

type Props = { title: string; children: ReactNode; submit: () => Promise<unknown>; close: () => void; action: string; disabled?: boolean; wide?: boolean }
export function CourseDialog({ title, children, submit, close, action, disabled, wide }: Props) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const danger = action === 'Delete' || action === 'Remove' || action === 'Disable'
  async function save(e: FormEvent) {
    e.preventDefault()
    if (disabled || busy) return
    setBusy(true)
    setError('')
    try { await submit() }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'Unable to save changes.') }
    finally { setBusy(false) }
  }
  return <Modal opened centered size={wide ? 840 : 520} onClose={() => { if (!busy) close() }}
    styles={{ header: { background: danger ? '#dc3545' : '#198754', color: 'white' },
      title: { fontSize: 20 }, close: { color: 'white' }, body: { paddingTop: 18 } }} title={title}>
    <form onSubmit={save}><Stack>
      {children}
      {error && <Alert color="red">{error}</Alert>}
      <Group justify="flex-end">
        <Button color="gray" disabled={busy} type="button" data-autofocus={danger ? true : undefined} onClick={close}>{action ? 'Cancel' : 'Close'}</Button>
        {action && <Button type="submit" color={danger ? '#dc3545' : '#198754'} disabled={disabled} loading={busy}
          leftSection={<Icon name={action === 'Disable' ? 'ban' : danger ? 'trash' : 'save'} />}>{action}</Button>}
      </Group>
    </Stack></form>
  </Modal>
}

type UploadProps = { path: string; template: string; qualifications?: Qualification[]; close: () => void; saved: () => void }
export function CourseUpload({ path, template, qualifications, close, saved }: UploadProps) {
  const [id, setId] = useState<string | null>(null)
  const [file, setFile] = useState<File | null>(null)
  const [report, setReport] = useState<Report>()
  async function submit() {
    if (!file || !/\.xlsx?$/i.test(file.name) || file.size > 5_000_000) throw new Error('Choose a valid Excel file up to 5 MB.')
    const body = new FormData()
    body.append('file', file)
    if (id) body.append('qualificationId', id)
    const response = await write(path, 'POST', body)
    setReport(await response.json())
  }
  return <CourseDialog title={qualifications ? 'Upload Excel File' : 'Upload Students Excel'}
    action={report ? '' : 'Upload and Import'} submit={submit} close={() => report?.created ? saved() : close()}
    disabled={!!report || !file || (!!qualifications && !id)}>
    {report ? <>
      <Text fw={600}>{report.created} imported · {report.errors.length} failed</Text>
      {report.errors.length > 0 && <Alert color="red">{report.errors.map(e => <div key={e}>{e}</div>)}</Alert>}
    </> : <>
      {qualifications && <Select label="Select Qualification" searchable required data={qualificationOptions(qualifications)} value={id} onChange={setId} />}
      <FileInput label="Select Excel File" required accept=".xlsx,.xls" description="Up to 1,000 rows · 5 MB maximum" value={file} onChange={setFile} />
      <Alert color="blue">{qualifications ? 'Use CourseName, CourseCode and NumberOfAssessments as column headers.'
        : 'Use StudentId and Email as column headers. Provide at least one per row. Both must match the same existing college student when supplied.'}</Alert>
      <Button component="a" href={apiUrl(template)} download variant="outline" color="blue" leftSection={<Icon name="download" />}>Download Template</Button>
    </>}
  </CourseDialog>
}
