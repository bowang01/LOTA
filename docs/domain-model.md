# Domain model

The following describes the existing code; it is not a complete statement of institutional policies.

- A `Qualification` can contain courses; a `Course` has learning outcomes.
- A `TrimesterCourse` connects a course and trimester, optionally with a tutor. It is also called a course offering in DTOs.
- An `Assessment` can be associated with a course offering and learning outcomes.
- Student enrolments and assessment/learning-outcome scores are represented by `StudentCourse`, `StudentAssessmentScore` and `StudentLOScore`.
- `ApplicationUser` is an Identity user and can represent staff or students.

One school contains multiple colleges. A user may belong to several colleges and hold multiple, independently assigned roles in each. New college-scoped business endpoints check active membership and related-entity ownership. Legacy MVC business routes are restricted and must not be treated as tenant-safe. Existing records were assigned to `it school` (`IT`); see the migration history for database details. Do not infer grading rules from these relationships.
