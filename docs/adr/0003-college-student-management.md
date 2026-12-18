# College student management

Accepted and implemented on 2026-12-18.

## Context

The school has one Identity account per person. Student numbers are stored on that account. A student may enrol in more than one college and may also be a tutor. The legacy student service can remove a whole account and its academic history.

## Decision

The React student roster at `/students` uses the college admin workspace. New student accounts require a school-wide student number. An existing account can receive its first student number when the Student role is assigned. Where a number is already present, the supplied value must match it. The editor cannot change it. Serializable transactions guard number checks and writes in the new workspace.

The student roster shares account editing and invitation handling with [tutor management](0002-college-tutor-management.md). Shared and inactive profiles are read-only. The management roster includes inactive entries. Course enrolment selectors still use the default active list.

Student selection spans all matching rows, including other pages. Removal affects only the selected college's Student roles. Active enrolments or missing assignments block the entire batch. Academic records, other memberships and user accounts are retained.

## Consequences

Student imports require StudentID and Email. FirstName and SurName are optional. Store student numbers as text in Excel to preserve leading zeros. Importing an existing email or student number reports an error for that row. Use Assign existing account to reuse a school account.

Legacy records without student numbers are left unchanged until an ID is supplied during assignment. Direct database writes and legacy services do not participate in the workspace's student number validation.
