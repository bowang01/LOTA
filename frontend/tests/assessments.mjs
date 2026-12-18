import assert from 'node:assert/strict'
import { chromium } from 'playwright-core'

// Run against the local Vite server. API responses are synthetic and never touch a database.
const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL || 'msedge' })
try {
  const page = await browser.newPage()
  page.setDefaultTimeout(5000)
  const group = { id: 'current', courseId: 'course', courseCode: 'NOW', courseName: 'Current course', academicYear: 2026,
    trimesterNumber: 2, current: true, active: true, expectedAssessmentCount: 3, assessments: [] }
  const old = { ...group, id: 'old', courseCode: 'OLD', courseName: 'Old course', trimesterNumber: 1, current: false, assessments: [] }
  const details = new Map()
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url())
    const path = url.pathname
    const method = route.request().method()
    let body
    if (path === '/api/auth/me') body = { userId: 'admin', userName: 'Admin', roles: [], hasPassword: true, mustChangePassword: false }
    else if (path === '/api/auth/csrf') body = { token: 'test' }
    else if (path === '/api/colleges') body = [{ id: 'college', name: 'College', code: 'C', roles: ['Admin'] }]
    else if (path.endsWith('/assessments/management')) body = [group, old]
    else if (path.endsWith('/assessment-types')) body = [{ id: 'type', assessmentTypeName: 'Test' }]
    else if (path.endsWith('/learning-outcomes')) body = [{ id: 'lo1', loName: 'LO1', description: 'First' }, { id: 'lo2', loName: 'LO2', description: 'Second' }]
    else if (path.includes('/assessments/') && path.endsWith('/scores')) body = { assessmentName: path.includes('/a2/') ? 'Assessment 2' : 'Updated assessment',
      outcomes: [{ id: 'm1', loId: 'lo1', name: 'LO1', maximum: 100 }], students: [{ studentId: 's1', firstName: 'Test', lastName: 'Student' }], scores: [] }
    else if (path.includes('/offerings/current/assessments')) {
      const id = path.split('/').at(-1)
      if (method === 'POST') {
        const request = route.request().postDataJSON()
        const newId = 'a' + (details.size + 1)
        details.set(newId, request)
        group.assessments.push({ id: newId, assessmentName: request.name, assessmentTypeName: 'Test', weight: request.weight, score: request.score, hasScores: false })
        body = { id: newId }
      } else if (method === 'GET') body = details.get(id)
      else if (method === 'PUT') {
        const request = route.request().postDataJSON()
        details.set(id, request)
        Object.assign(group.assessments.find(a => a.id === id), { assessmentName: request.name, weight: request.weight, score: request.score })
      } else if (method === 'DELETE') {
        details.delete(id)
        group.assessments = group.assessments.filter(a => a.id !== id)
      }
    } else throw new Error('Unexpected request: ' + method + ' ' + path)
    await route.fulfill(body === undefined ? { status: 204 } : { json: body })
  })
  await page.goto('http://127.0.0.1:5173/assessments')
  await page.getByText('Current course', { exact: true }).waitFor()
  assert.equal(await page.getByText('Old course', { exact: true }).count(), 0)
  async function add(name) {
    await page.getByRole('button', { name: 'Add Assessment' }).click()
    await page.getByRole('combobox', { name: 'Course', exact: true }).click()
    await page.getByRole('option').filter({ hasText: 'Current course' }).click()
    await page.getByLabel('Assessment Name').fill(name)
    await page.getByRole('combobox', { name: 'Assessment Type' }).click()
    await page.getByRole('option', { name: 'Test', exact: true }).click()
    await page.getByLabel('Weight (%)').fill('30')
    await page.getByLabel(/^Score/).fill('100')
    for (const lo of ['LO1', 'LO2']) {
      await page.getByRole('checkbox', { name: new RegExp(lo) }).check()
      await page.getByLabel(lo + ' score').fill('50')
    }
    await page.getByRole('button', { name: 'Add', exact: true }).click()
    await page.getByText('Assessment added.').waitFor()
  }
  await add('Assessment 1')
  await add('Assessment 2')
  assert.deepEqual(details.get('a2').outcomes.map(o => o.learningOutcomeId), ['lo1', 'lo2'])
  group.assessments[0].hasScores = true
  await page.reload()
  const row = page.getByRole('row').filter({ hasText: 'Assessment 1' })
  assert.equal(await row.getByRole('button', { name: 'Delete Assessment' }).isDisabled(), true)
  await row.getByRole('button', { name: 'Edit Assessment' }).click()
  assert.equal(await page.getByLabel(/^Score/).getAttribute('readonly'), '')
  assert.equal(await page.getByRole('checkbox', { name: /LO1/ }).isDisabled(), true)
  assert.equal(await page.getByLabel('LO1 score').getAttribute('readonly'), '')
  await page.getByLabel('Assessment Name').fill('Updated assessment')
  await page.getByLabel('Weight (%)').fill('35')
  await page.getByRole('button', { name: 'Update', exact: true }).click()
  await page.getByText('Updated assessment', { exact: true }).waitFor()
  await page.evaluate(() => sessionStorage.setItem('score-tab:college:current', 'a1'))
  await page.getByRole('row').filter({ hasText: 'Assessment 2' }).getByRole('link', { name: 'LO Scores' }).click()
  await page.getByRole('heading', { name: 'LO Score', exact: true }).waitFor()
  assert.equal(new URL(page.url()).pathname, '/scores')
  assert.equal(await page.getByRole('tab', { name: /Assessment 2/ }).getAttribute('aria-selected'), 'true')
  await page.getByRole('tab', { name: /Updated assessment/ }).click()
  assert.equal(new URL(page.url()).searchParams.get('assessmentId'), 'a1')
  await page.reload()
  assert.equal(await page.getByRole('tab', { name: /Updated assessment/ }).getAttribute('aria-selected'), 'true')
  await page.goto('http://127.0.0.1:5173/scores?offeringId=current')
  assert.equal(await page.getByRole('tab', { name: /Updated assessment/ }).getAttribute('aria-selected'), 'true')
  await page.goto('http://127.0.0.1:5173/assessments')
  await page.getByText('Updated assessment', { exact: true }).waitFor()
  await page.getByRole('row').filter({ hasText: 'Assessment 2' }).getByRole('button', { name: 'Delete Assessment' }).click()
  await page.getByRole('button', { name: 'Delete', exact: true }).click()
  await page.getByText('Assessment deleted.').waitFor()
  assert.equal(details.has('a2'), false)
} finally {
  await browser.close()
}
