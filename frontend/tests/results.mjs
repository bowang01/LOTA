import test from 'node:test'
import assert from 'node:assert/strict'
import { courseResult } from '../src/resultMath.ts'

const mark = (original, maximum, score = original) => ({
  absent: false, original, maximum, outcomes: [{ score, maximum }],
})
const absent = { ...mark(19, 20), absent: true }

test('absence excludes even previously saved marks and their maximum', () => {
  const result = courseResult(3, [mark(24, 30), absent, mark(36, 50)])
  assert.equal(result.total, 60)
  assert.equal(result.maximum, 80)
  assert.equal(result.total / result.maximum, 0.75)
  assert.equal(result.status, 'Course Passed')
})

test('absence, zero and missing marks are distinct', () => {
  assert.equal(courseResult(1, [absent]).status, 'N/A')
  assert.equal(courseResult(1, [mark(0, 20)]).status, 'Course Failed')
  assert.equal(courseResult(1, [mark(undefined, 20)]).status, 'Pending')
  assert.equal(courseResult(2, [mark(20, 20)]).eligible, false)
  assert.equal(courseResult(1, [{ ...mark(20, 20), outcomes: [] }]).status, 'Pending')
})

test('original marks determine eligibility and final numeric marks determine LO pass', () => {
  const results = score => courseResult(2, [mark(5, 20, score), mark(15, 20)])
  assert.equal(results(0).eligible, true)
  assert.equal(results(9.99).successful, false)
  assert.equal(results(10).successful, true)
  assert.equal(results(15).total, 20)
  assert.equal(courseResult(1, [mark(9.99, 20, 20)]).eligible, false)
})
