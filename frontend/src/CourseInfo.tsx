import { Badge, Paper, SimpleGrid, Stack, Text, Title } from '@mantine/core'
import type { Course } from './courseApi'

export function CourseInfo({ course }: { course: Course }) {
  return <Paper p="lg" shadow="sm"><Stack>
    <Title order={3}>Course Information</Title>
    <SimpleGrid cols={{ base: 1, sm: 2 }}>
      {[['Course Name', course.courseName], ['Course Code', course.courseCode], ['Assessments', course.expectedAssessmentCount], ['Level', course.level],
        ['Qualification', course.qualificationName], ['Status', course.isActive ? 'Active' : 'Inactive']].map(([label, value]) =>
        <div key={label}><Text size="sm" c="dimmed">{label}</Text><Text fw={600}>{value || 'N/A'}</Text></div>)}
    </SimpleGrid>
    <div><Text size="sm" c="dimmed">Description</Text><Text style={{ whiteSpace: 'pre-wrap' }}>{course.description || 'No description'}</Text></div>
    <Title order={4}>Learning Outcomes</Title>
    {course.outcomes.map(lo => <div key={lo.id}><Badge color="blue">{lo.loName}</Badge><Text>{lo.description}</Text></div>)}
    {!course.outcomes.length && <Text c="dimmed">No learning outcomes defined for this course.</Text>}
  </Stack></Paper>
}
