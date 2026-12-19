import { chromium } from 'playwright-core'
import assert from 'node:assert/strict'

const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL || 'msedge', headless: true })
try {
  const page = await browser.newPage()
  await page.goto(process.env.VISITOR_TEST_URL || 'http://127.0.0.1:3000')
  await page.getByRole('button', { name: 'Visitor experience' }).click()
  await page.getByRole('button', { name: 'Tutor', exact: true }).click()
  await page.getByText('Demo College', { exact: false }).first().waitFor()
  await page.getByRole('button', { name: /Manage Courses/ }).waitFor()
  const cookies = await page.context().cookies()
  assert.ok(cookies.some(cookie => cookie.name === '.LOTA.Visitor.Identity'))
  assert.equal((await page.request.get(new URL('/api/auth/me', page.url()).href)).status(), 401)
  await page.getByRole('button', { name: 'Logout' }).click()
  await page.getByRole('button', { name: 'Visitor experience' }).waitFor()
  const admin = page.getByRole('button', { name: 'College Admin', exact: true })
  if (!await admin.isVisible()) await page.getByRole('button', { name: 'Visitor experience' }).click()
  await admin.click()
  await page.getByRole('button', { name: 'Course Offerings', exact: true }).click()
  await page.getByText(/Programming Fundamentals/).first().waitFor()
  assert.equal(await page.getByRole('combobox', { name: 'Current Trimester' }).inputValue(), '2026 - Trimester 3')
  console.log('Visitor role selection and real login passed')
} finally {
  await browser.close()
}
