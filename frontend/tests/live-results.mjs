import assert from 'node:assert/strict'
import { chromium } from 'playwright-core'

const target = process.env.LOTA_TEST_SERVER
if (!target || !/^http:\/\/127\.0\.0\.1:\d+$/.test(target)) throw new Error('A local test server is required')
const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL || 'msedge' })
try {
  const page = await browser.newPage()
  page.setDefaultTimeout(7000)
  await page.route('**/api/**', async route => {
    const url = new URL(route.request().url())
    await route.fulfill({ response: await route.fetch({ url: target + url.pathname + url.search }) })
  })
  await page.goto('http://localhost:3000/login')
  await page.getByLabel('Email').fill('student@example.test')
  await page.getByLabel('Password').fill('TestOnly!234')
  await page.getByRole('button', { name: /sign in/i }).click()
  await page.locator('nav').getByRole('button', { name: 'LO Results', exact: true }).click()
  await page.getByText('Student Information').waitFor()
  await page.getByRole('combobox', { name: 'Course', exact: true }).click()
  await page.getByText('TEST - Alpha course', { exact: true }).click()
  await page.getByText('N/A (Not Attended)').waitFor()
  await page.getByText('Original marks: 120/200 (60.0%). Absent assessments are excluded.').waitFor()
  assert.equal(await page.getByText('90/100', { exact: true }).count(), 1)
} finally {
  await browser.close()
}
