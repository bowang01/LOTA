export const sumMarks = (values: number[]) => values.reduce((sum, value) => sum + Math.round(value * 100), 0) / 100
export const passed = (score: number, maximum: number) => maximum > 0 && Math.round(score * 100) * 2 >= Math.round(maximum * 100)
export const percentage = (score: number, maximum: number) => maximum > 0 ? (score * 100 / maximum).toFixed(1) + '%' : '—'
