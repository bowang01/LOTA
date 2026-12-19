import { apiFetch } from './api'
import { useEffect, useState } from 'react'
import { ActionIcon, Alert, Badge, Button, Group, Loader, Paper, Stack, Table, Text, Title } from '@mantine/core'
import QualificationForm, { type Dialog, type Qualification } from './QualificationForm'

export default function Qualifications({ collegeId, collegeName }: { collegeId: string; collegeName: string }) {
  const base = '/api/colleges/' + encodeURIComponent(collegeId) + '/workspace'
  const [rows, setRows] = useState<Qualification[]>()
  const [dialog, setDialog] = useState<Dialog>()
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [revision, setRevision] = useState(0)

  useEffect(() => {
    const abort = new AbortController()
    apiFetch(base + '/qualifications', { cache: 'no-store', signal: abort.signal })
      .then(response => {
        if (!response.ok) throw new Error('Unable to load qualifications.')
        return response.json()
      })
      .then(data => { if (!abort.signal.aborted) setRows(data) })
      .catch(e => { if (!abort.signal.aborted) setError(e.message) })
    return () => abort.abort()
  }, [base, revision])

  function refresh() {
    setError('')
    setRows(undefined)
    setRevision(value => value + 1)
  }

  return <Stack gap="lg">
    <Group justify="space-between">
      <Title order={2} fz={32}>Manage Qualifications</Title>
      <Button color="#198754" leftSection={<i aria-hidden="true" className="fas fa-plus" />}
        onClick={() => setDialog({ mode: 'add' })}>Add Qualification</Button>
    </Group>
    {notice && <Alert withCloseButton onClose={() => setNotice('')}>{notice}</Alert>}
    <Paper shadow="sm" radius="sm">
      <Group gap="xs" p="md">
        <i aria-hidden="true" className="fas fa-certificate" style={{ color: '#0d6efd', fontSize: 20 }} />
        <Title order={3} fz={20}>Qualification List</Title>
        {rows && <Badge color="#0d6efd" radius="sm" size="lg">{rows.length}</Badge>}
      </Group>
      {error ? <Alert color="red">{error} <Button variant="subtle" onClick={refresh}>Retry</Button></Alert>
        : <div style={{ overflowX: 'auto' }}>
          <Table highlightOnHover verticalSpacing={8} horizontalSpacing={8}>
            <Table.Thead bg="#f8f9fa"><Table.Tr>
              <Table.Th>Qualification Name</Table.Th>
              <Table.Th>Qualification Type</Table.Th>
              <Table.Th visibleFrom="sm">Level</Table.Th>
              <Table.Th visibleFrom="lg">Status</Table.Th>
              <Table.Th>Actions</Table.Th>
            </Table.Tr></Table.Thead>
            <Table.Tbody>
              {rows?.map(row => <Table.Tr key={row.id}>
                <Table.Td style={{ overflowWrap: 'anywhere' }}>{row.qualificationName || 'N/A'}</Table.Td>
                <Table.Td style={{ overflowWrap: 'anywhere' }}>{row.qualificationType || 'N/A'}</Table.Td>
                <Table.Td visibleFrom="sm"><Badge color="#0dcaf0" radius="sm">{row.level || 'N/A'}</Badge></Table.Td>
                <Table.Td visibleFrom="lg"><Badge color={row.isActive ? '#198754' : '#6c757d'} radius="sm" tt="none">
                  {row.isActive ? 'Active' : 'Inactive'}
                </Badge></Table.Td>
                <Table.Td><ActionIcon.Group>
                  <ActionIcon color="#198754" aria-label="Edit" title="Edit" onClick={() => setDialog({ mode: 'edit', row })}>
                    <i aria-hidden="true" className="fas fa-edit" />
                  </ActionIcon>
                  <ActionIcon color="#dc3545" aria-label="Delete" title="Delete" onClick={() => setDialog({ mode: 'delete', row })}>
                    <i aria-hidden="true" className="fas fa-trash" />
                  </ActionIcon>
                </ActionIcon.Group></Table.Td>
              </Table.Tr>)}
              {!rows?.length && <Table.Tr><Table.Td colSpan={5} ta="center" py="xl" c="dimmed">
                {!rows ? <Loader /> : <>
                  <i aria-hidden="true" className="fas fa-certificate fa-2x" />
                  <Text mt="md">No qualifications found</Text>
                  <small>Click “Add Qualification” to create the first qualification</small>
                </>}
              </Table.Td></Table.Tr>}
            </Table.Tbody>
          </Table>
        </div>}
    </Paper>
    {dialog && <QualificationForm base={base} collegeName={collegeName} dialog={dialog}
      onCancel={() => setDialog(undefined)} onSaved={message => { setDialog(undefined); setNotice(message); refresh() }} />}
  </Stack>
}
