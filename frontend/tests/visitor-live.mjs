import assert from 'node:assert/strict'

const base = process.env.VISITOR_TEST_URL || 'http://127.0.0.1:3000'
async function session(role) {
  const cookies = new Map()
  async function request(path, options = {}, visitor = true) {
    const headers = new Headers(options.headers)
    headers.set('Cookie', [...cookies].map(([key, value]) => `${key}=${value}`).join('; '))
    const response = await fetch(base + (visitor ? '/visitor' : '') + path, { ...options, headers, redirect: 'manual' })
    for (const cookie of response.headers.getSetCookie()) {
      const [pair] = cookie.split(';')
      const index = pair.indexOf('=')
      cookies.set(pair.slice(0, index), pair.slice(index + 1))
    }
    return response
  }
  let response = await request('/api/auth/csrf')
  assert.equal(response.status, 200, 'Visitor environment is ready')
  const { token } = await response.json()
  response = await request('/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify({ email: `${role.toLowerCase()}@visitor.lota.test`, password: 'VisitorDemo!2026', rememberMe: false }) })
  assert.equal(response.status, 204, `${role} login`)
  assert.equal((await request('/api/auth/me', {}, false)).status, 401, 'Visitor cannot access the regular session')
  response = await request('/api/colleges')
  assert.equal(response.status, 200)
  const colleges = await response.json()
  const college = colleges.find(item => item.code === 'IT')
  assert.ok(college?.roles.includes(role), `${role} membership`)
  return { request, id: college.id }
}

const admin = await session('Admin')
const tutor = await session('Tutor')
const student = await session('Student')
assert.equal((await admin.request('/api/school/colleges')).status, 404)
assert.equal(admin.id, tutor.id)
assert.equal(admin.id, student.id)
for (const [user, path, expected] of [
  [admin, 'workspace/courses', 200], [tutor, 'tutor/offerings', 200],
  [student, 'student/results', 200], [student, 'workspace/courses', 403],
  [tutor, 'workspace/courses', 403],
]) {
  const response = await user.request(`/api/colleges/${user.id}/${path}`)
  assert.equal(response.status, expected, path)
}
const coursesResponse = await admin.request(`/api/colleges/${admin.id}/workspace/courses`)
const courses = await coursesResponse.json()
if (process.env.VISITOR_TEST_MUTATE === '1') {
  const qualificationsResponse = await admin.request(`/api/colleges/${admin.id}/workspace/qualifications`)
  const qualifications = await qualificationsResponse.json()
  const csrfResponse = await admin.request('/api/auth/csrf')
  const { token } = await csrfResponse.json()
  const response = await admin.request(`/api/colleges/${admin.id}/workspace/courses`, {
    method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
    body: JSON.stringify({ name: 'Reset test course', code: 'RESETTEST', qualificationId: qualifications[0].id, expectedAssessmentCount: 1 }),
  })
  assert.equal(response.status, 201, await response.text())
} else if (process.env.VISITOR_TEST_CLEAN === '1') {
  assert.ok(!courses.some(course => course.courseCode === 'RESETTEST'), 'Reset removed visitor changes')
  assert.equal(courses.filter(course => /^DEMO1\d\d$/.test(course.courseCode)).length, 12)
  assert.deepEqual([...new Set(courses.filter(course => /^DEMO1\d\d$/.test(course.courseCode))
    .map(course => course.outcomes.length))].sort(), [1, 2, 3, 4, 5])
  assert.equal(courses.find(course => course.courseCode === 'DEMO112').isActive, false)
  const college = `/api/colleges/${admin.id}`
  async function data(user, path) {
    const response = await user.request(college + path)
    assert.equal(response.status, 200, path)
    return response.json()
  }
  const roster = await data(admin, '/workspace/students?includeInactive=true')
  assert.ok(roster.length >= 24, 'Admin has a full student roster')
  const terms = await data(admin, '/workspace/trimesters')
  const adminOfferings = await data(admin, '/workspace/offerings')
  const latest = terms.find(term => term.id.startsWith('demo-term'))
  assert.equal(latest.academicYear, 2026)
  assert.equal(latest.trimesterNumber, 3)
  assert.ok(adminOfferings.some(offering => offering.trimesterId === latest.id && offering.isActive))
  const offerings = await data(tutor, '/tutor/offerings')
  assert.equal(offerings.filter(offering => offering.courseCode.startsWith('DEMO')).length, 6)
  const unassigned = await tutor.request(college + '/tutor/offerings/DEMO107-term-1/assessments')
  assert.equal(unassigned.status, 404, 'Tutor cannot inspect another tutor’s assessment')
  const sheet = await data(tutor, '/assessments/DEMO101-term-1-a1/scores')
  assert.ok(sheet.students.length >= 8, 'Tutor has a class to grade')
  assert.equal(sheet.outcomes.length, 2)
  const emptySheet = await data(tutor, '/assessments/DEMO110-term-3-a1/scores')
  assert.ok(emptySheet.students.length >= 8)
  assert.equal(emptySheet.scores.length, 0, 'Tutor can start grading an unmarked assessment')
  const studentResults = await data(student, '/student/results')
  const results = new Map(studentResults.offerings.map(o => [o.courseCode, o.assessments]))
  assert.equal(results.size, 6)
  assert.ok(results.get('DEMO101').every(a => a.result?.totalScore >= 50))
  assert.ok(results.get('DEMO102').some(a => a.outcomes.some(o => o.isRetake)))
  assert.ok(results.get('DEMO103').some(a => a.result?.status === 'NotAttended'))
  assert.ok(results.get('DEMO104').some(a => !a.result))
  assert.ok(results.get('DEMO108').every(a => a.result?.totalScore < 50))
  const repeat = studentResults.offerings.find(o => o.courseCode === 'DEMO105')
  const failed = repeat.assessments.filter(a => a.outcomes.some(o => o.loId === 'DEMO105-lo1' && o.score * 2 < o.maximum))
  assert.equal(failed.length, 2, 'The same LO failed in two assessments')
  assert.equal(repeat.assessments.length, 3)
  assert.ok(repeat.assessments.reduce((total, a) => total + a.result.totalScore, 0) >= 150)
  if (process.env.VISITOR_TEST_RETAKE === '1') {
    const demoStudent = sheet.students.find(s => s.email === 'student@visitor.lota.test')
    assert.ok(demoStudent)
    const endpoint = college + `/offerings/${repeat.offeringId}/results/students/${demoStudent.studentId}/retakes`
    const { token } = await (await tutor.request('/api/auth/csrf')).json()
    const scores = failed.map(a => ({ mappingId: a.id + '-lo1', score: 15 }))
    const submit = entries => tutor.request(endpoint, {
      method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
      body: JSON.stringify({ outcomeId: 'DEMO105-lo1', scores: entries }),
    })
    assert.equal((await submit(scores.slice(0, 1))).status, 400)
    const response = await submit(scores)
    assert.equal(response.status, 204, await response.text())
    const refreshed = await data(student, '/student/results')
    const updated = refreshed.offerings.find(o => o.offeringId === repeat.offeringId)
    assert.equal(updated.assessments.filter(a => a.outcomes.some(o => o.loId === 'DEMO105-lo1' && o.isRetake && o.score === 15)).length, 2)
    assert.deepEqual(updated.assessments.map(a => a.result.totalScore), repeat.assessments.map(a => a.result.totalScore))
  }
  if (process.env.VISITOR_TEST_WRITE === '1') {
    const demoStudent = sheet.students.find(s => s.email === 'student@visitor.lota.test')
    assert.ok(demoStudent)
    const original = sheet.scores.find(s => s.studentId === demoStudent.studentId).scores
      .filter(s => s.isActive).map(s => ({ mappingId: s.assessmentLearningOutcomeId, score: s.score }))
    const { token } = await (await tutor.request('/api/auth/csrf')).json()
    async function save(scores) {
      const response = await tutor.request(college + `/assessments/${sheet.id}/scores/students/${demoStudent.studentId}`, {
        method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ scores }),
      })
      assert.equal(response.status, 204, await response.text())
    }
    const updated = original.map((entry, index) => index === 0 ? { ...entry, score: entry.score + 1 } : entry)
    await save(updated)
    try {
      const refreshed = await data(student, '/student/results')
      const recorded = refreshed.offerings.find(o => o.courseCode === 'DEMO101').assessments.find(a => a.id === sheet.id)
      assert.equal(recorded.result.totalScore, updated.reduce((total, entry) => total + entry.score, 0))
    } finally {
      await save(original)
    }
  }
}
console.log('Visitor logins, college membership and role boundaries passed')
