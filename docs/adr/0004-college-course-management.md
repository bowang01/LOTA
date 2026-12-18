# College course management

Accepted and implemented on 2026-12-18.

## Context

A course defines its learning outcomes for all offerings in one college. A course offering connects a course, trimester, optional tutor and enrolled students. The legacy views used global queries, including student lookups.

## Decision

The React pages use `/courses`, `/offerings` and `/tutor-courses`. The old Admin and Tutor course view URLs redirect to these pages. Legacy API endpoints keep their existing restrictions.

College administrators manage the catalogue, import courses into an active qualification and create offerings. A batch of offerings is committed together for one trimester. Courses with linked offerings cannot be deleted. Removing an offering requires confirmation and deletes its enrolments, assessments, mappings and scores in one transaction.

A tutor can edit the description and learning outcomes of a course with an active assignment in the selected college. These fields belong to the course, so edits apply across its offerings. An outcome linked to an assessment cannot be removed.

Enrolment management is available to college administrators and assigned tutors. Both selections and Excel rows resolve to active students in the selected college. When a row contains both a student number and an email, both must identify the same student. Existing grades block individual enrolment removal.

## Consequences

Course codes are unique within each college. Imports report rejected rows and save valid rows. A student account must be registered before enrolment. The offering list starts with the latest active trimester and permits selection of another active trimester.
