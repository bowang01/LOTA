export const sumMarks = (values: number[]) => values.reduce((sum, value) => sum + Math.round(value * 100), 0) / 100
export const passed = (score: number, maximum: number) => maximum > 0 && Math.round(score * 100) * 2 >= Math.round(maximum * 100)
export const percentage = (score: number, maximum: number) => maximum > 0 ? (score * 100 / maximum).toFixed(1) + '%' : '—'

type AssessmentResult = {
  absent: boolean
  original?: number
  maximum: number
  outcomes: { score?: number; maximum: number }[]
}

export function courseResult(expected: number, assessments: AssessmentResult[]) {
  const attended = assessments.filter(a => !a.absent)
  const total = sumMarks(attended.map(a => a.original ?? 0))
  const maximum = sumMarks(attended.map(a => a.maximum))
  const complete = expected > 0 && expected === assessments.length && attended.every(a =>
    a.original != null && a.maximum > 0 && sumMarks(a.outcomes.map(o => o.maximum)) === a.maximum &&
    a.outcomes.every(o => !o.maximum || o.score != null))
  const eligible = complete && passed(total, maximum)
  const successful = eligible && attended.every(a => a.outcomes.every(o => !o.maximum || passed(o.score!, o.maximum)))
  const status = !complete ? 'Pending' : !maximum ? 'N/A' : !eligible ? 'Course Failed'
    : successful ? 'Course Passed' : 'LO Below 50%'
  return { total, maximum, complete, eligible, successful, status }
}
