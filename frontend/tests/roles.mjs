import assert from 'node:assert/strict'
import { chromium } from 'playwright-core'

// Run against the local Docker frontend. All API responses are simulated.
const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL || 'msedge' })
try {
  const page = await browser.newPage()
  page.setDefaultTimeout(5000)
  const errors = []
  const writes = []
  const requests = []
  page.on('pageerror', error => errors.push(error.message))
  let userId = 'one'
  let superAdmin = false
  let required = false
  const colleges = [
    { id: 'empty', code: 'E', name: 'Empty', roles: [] },
    { id: 'a', code: 'A', name: 'Alpha', roles: ['Admin', 'Tutor'] },
    { id: 'b', code: 'B', name: 'Beta', roles: ['Student', 'Tutor'] },
  ]
  await page.route('**/api/**', route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    requests.push(path)
    if (request.method() !== 'GET') {
      if (!superAdmin || !path.startsWith('/api/school/') || request.headers()['x-csrf-token'] !== 'test-token')
        errors.push('Unexpected write to ' + path)
      writes.push([request.method(), path])
      return route.fulfill({ status: 204 })
    }
    let json = []
    if (path === '/api/auth/csrf') json = { token: 'test-token' }
    if (path === '/api/auth/me') json = { userId, hasPassword: true, mustChangePassword: required, roles: superAdmin ? ['SuperAdmin'] : [] }
    if (path === '/api/colleges') json = colleges
    if (path.endsWith('/student/results')) json = { student: { firstName: 'Test', lastName: 'Student' }, offerings: [] }
    if (path === '/api/school/colleges') json = colleges.map(c => ({ ...c, isActive: c.id !== 'empty', activeAdminCount: 1 }))
    if (path === '/api/school/administrators') json = colleges.map(c => ({
      collegeId: c.id, userId: 'admin', firstName: c.id, lastName: 'Administrator', email: c.id + '@example.test', isActive: true,
    }))
    return route.fulfill({ json })
  })
  const home = 'http://localhost:3000'
  const nav = name => page.locator('nav').getByRole('button', { name, exact: true })
  const college = page.getByRole('combobox', { name: 'College', exact: true })
  const role = page.getByRole('combobox', { name: 'Role', exact: true })
  const brand = page.locator('.portal-brand')
  const checkRole = async name => {
    await brand.filter({ hasText: 'LOTA ' + name + ' Portal' }).waitFor()
    assert.equal(await nav('Manage Students').count(), name === 'Admin' ? 1 : 0)
    assert.equal(await nav('LO Scores').count(), ['Admin', 'Tutor'].includes(name) ? 1 : 0)
    assert.equal(await nav('LO Results').count(), name === 'SuperAdmin' ? 0 : 1)
  }
  await page.goto(home + '/login')
  await checkRole('Admin')
  assert.equal(await college.inputValue(), 'a')
  await role.selectOption('Tutor')
  await checkRole('Tutor')
  await college.selectOption('b')
  await role.selectOption('Student')
  await checkRole('Student')
  await nav('LO Results').click()
  await page.getByText('Student Information').waitFor()
  assert.ok(requests.includes('/api/colleges/b/student/results'))
  await page.reload()
  await checkRole('Student')
  assert.equal(await college.inputValue(), 'b')
  await nav('Change Password').click()
  await page.reload()
  await checkRole('Student')
  await page.getByRole('button', { name: 'Cancel' }).click()
  await college.selectOption('a')
  await checkRole('Tutor')
  await page.reload()
  await checkRole('Tutor')
  await page.goto(home + '/courses')
  await checkRole('Admin')
  await college.selectOption('b')
  await checkRole('Student')
  await nav('LO Results').click()
  await page.getByText('Student Information').waitFor()
  colleges[2].roles = ['Tutor']
  requests.length = 0
  await page.reload()
  await checkRole('Tutor')
  assert.equal(new URL(page.url()).pathname, '/dashboard')
  assert.ok(!requests.some(path => path.endsWith('/student/results')))
  await college.selectOption('empty')
  await page.getByText(/No workspace role assigned/).waitFor()
  assert.equal(await nav('LO Results').count(), 0)
  userId = 'two'
  await page.reload()
  await checkRole('Admin')
  assert.equal(await college.inputValue(), 'a')
  console.log('College and role switching, reload, revoked roles and account isolation passed')

  superAdmin = true
  requests.length = 0
  await page.reload()
  await checkRole('SuperAdmin')
  const button = name => page.getByRole('button', { name, exact: true })
  const dialog = page.getByRole('dialog')
  const submit = async name => {
    await dialog.getByRole('button', { name, exact: true }).click()
    await dialog.waitFor({ state: 'hidden' })
  }
  await page.getByText('Active Admin Assignments').waitFor()
  await nav('Manage Colleges').click()
  await button('Add College').click()
  await dialog.getByLabel('College Name').fill('Science')
  await dialog.getByLabel('College Code').fill('sci-1')
  await submit('Create College')
  await button('Edit Alpha').click()
  await dialog.getByLabel('College Name').fill('New Alpha')
  await submit('Save Changes')
  const row = name => page.getByRole('row').filter({ hasText: name })
  await row('Alpha').getByText('Disable').click()
  await submit('Cancel')
  await row('Alpha').getByText('Disable').click()
  await submit('Disable')
  await row('Empty').getByText('Enable').click()
  await submit('Enable')
  await row('Alpha').getByText(/Manage/).click()
  await page.getByText('a Administrator', { exact: true }).waitFor()
  assert.equal(await page.getByText('b Administrator', { exact: true }).count(), 0)
  const filter = page.getByPlaceholder('All colleges')
  await filter.click()
  await page.getByRole('option', { name: 'Beta (B)' }).click()
  await page.getByText('b Administrator', { exact: true }).waitFor()
  assert.equal(await page.getByText('a Administrator', { exact: true }).count(), 0)
  await button('Assign Existing Account').click()
  await dialog.getByLabel('Email').fill('existing@example.test')
  await submit('Assign Administrator')
  await button('Create Administrator').click()
  await dialog.getByLabel('First Name').fill('New')
  await dialog.getByLabel('Last Name').fill('Administrator')
  await dialog.getByLabel('Email').fill('new@example.test')
  await dialog.locator('input[type=password]').fill('MockOnly!123')
  await submit('Create Administrator')
  await button('Remove Role').click()
  await dialog.getByText(/without an active administrator/).waitFor()
  await submit('Remove')
  assert.deepEqual(writes, [
    ['POST', '/api/school/colleges'],
    ['PUT', '/api/school/colleges/a'],
    ['PUT', '/api/school/colleges/a/status'],
    ['PUT', '/api/school/colleges/empty/status'],
    ['POST', '/api/school/colleges/b/administrators'],
    ['POST', '/api/school/colleges/b/administrators/new'],
    ['DELETE', '/api/school/colleges/b/administrators/admin'],
  ])
  console.log('College management, administrator filters, confirmations and assignments passed')
  assert.ok(!requests.some(path => path.startsWith('/api/colleges')))
  required = true
  requests.length = 0
  await page.reload()
  await page.getByRole('heading', { name: 'Change Password Required' }).waitFor()
  assert.deepEqual(requests, ['/api/auth/me'])
  assert.deepEqual(errors, [])
  console.log('School administrator separation and mandatory password change passed')
} finally {
  await browser.close()
}
