# HTTP and API conventions

## Existing behaviour

Current MVC controllers use area routes, Identity roles, views and JSON responses. Responses and error handling are not yet uniform. These endpoints have not been audited for college isolation.

## Direction for new APIs

Design API contracts independently of Razor views; use explicit request and response DTOs, validation and consistent HTTP status codes. Document the authentication and error contract when implemented. Authorize the requested college against the authenticated user's active membership before querying or changing tenant data. A supplied college identifier is a selector, not proof of permission. Tests must cover unauthorized and cross-college requests.

`GET /api/session` returns the currently authenticated Identity user's ID and name. It uses the existing Identity cookie and returns HTTP 401 when unauthenticated; API authorization failures return HTTP 403 rather than a browser redirect. This endpoint does not provide college selection or tenant access.

Regular and visitor sign-ins issue authentication tickets with a 24-hour sliding lifetime. Remember me allows the regular sign-in cookie to persist across browser sessions. The visitor sign-in cookie is session-only.

The React login uses the existing Identity cookie with `GET /api/auth/csrf`, `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/change-password` and `POST /api/auth/logout`. POST requests require the antiforgery cookie and `X-CSRF-TOKEN` request header. Fetch a new token after authentication state changes. `me` reports the user's Identity roles and whether they must change their password; the React client presents the change form before its signed-in screen. This UI restriction is not a replacement for server-side enforcement on every legacy endpoint. The legacy Identity ChangePassword link redirects to `/change-password`. Identity determines the required-change state from the account. A mandatory change refreshes the session and clears the flag with the password update. An ordinary change signs the user out. Accounts without a local password retain the Identity SetPassword entry point. Password recovery remains in the Identity portal; two-factor sign-in is not implemented in the React client.

`GET /api/colleges` lists the signed-in user's active college memberships and their college-specific roles. `GET /api/colleges/{id}/access` verifies that user's active membership on the server and returns 403 for a non-member or inactive college. These endpoints do not make the existing global Admin API or MVC pages tenant-isolated. Do not use a client-selected college or global Identity role as proof of access to business data.

`GET /api/colleges/{id}/members` requires an active Admin role in that specific college; it never uses the global Identity role as a substitute. `CollegeAuthorize` provides this check for new college-scoped endpoints. Callers must still restrict data queries and writes to the authorized college.

`GET /api/colleges/{id}/workspace/{courses|qualifications|trimesters|students|tutors}` requires the college Admin role and scopes results to that college. Student and tutor lists come from active college memberships.

College workspace writes require the college Admin role and antiforgery token. They derive ownership from the authorized route and validate related records against the same college. The new workspace supports course, qualification, trimester, offering, enrolment and learning outcome management; legacy business writes remain restricted.

`POST /api/colleges/{id}/workspace/members` assigns an existing active account a Student or Tutor role in that college. `POST /api/colleges/{id}/workspace/members/new` creates a new account and membership atomically, with a mandatory first-login password change. Both require college Admin membership and antiforgery validation; privileged platform and school accounts cannot be assigned via the existing-member endpoint. Account profile identifiers remain global, not college-specific.

`GET /api/colleges/{id}/student/results` requires the college Student role and selects the student from the authenticated identity. Tutor offering and assessment reads require the college Tutor role and the requesting tutor to be assigned to the offering. Score-sheet reads and writes require college Admin or the assigned college Tutor. Student enrolment, college ownership, outcome mappings and score limits are validated server-side. The original score and attendance are locked for the affected student and assessment after a retake result is recorded.

An assessment with recorded scores or attendance may have its name, type and weight edited, subject to the offering's total weight limit. Its total score and learning outcome mappings and maxima cannot be changed, and it cannot be deleted. Additional assessments may be created until the offering's planned assessment count is reached; the usual total weight limit still applies.

College Admin can remove Student or Tutor roles only when the user has no active enrolments or assigned active offerings respectively. Enrolment removal is scoped to the college and is rejected when assessment scores exist. These operations do not delete the global account or the user's memberships in other colleges.

`GET` and `POST /api/school/colleges` and `POST /api/school/colleges/{id}/administrators` require an active `SuperAdmin` Identity role checked against the current user store and a completed password change. Mutations require antiforgery validation. Assigning an existing college administrator requires an active account; super administrator accounts are rejected. Adding another college disables legacy business endpoints until data isolation is completed.

`POST /api/school/colleges/{id}/administrators/new` creates a separate active account with a temporary password and a college-specific Admin membership in one transaction. It does not grant a global Identity Admin role; the new account must change its password before accessing college endpoints.

`GET /api/school/colleges/{id}/administrators` lists administrators of the selected college. `DELETE /api/school/colleges/{id}/administrators/{userId}` removes only that college's Admin role; the account, other college roles and memberships are preserved. Both require the school super administrator role; deletion also requires an antiforgery token.

`PUT /api/school/colleges/{id}/status` enables or disables a college. It requires the school super administrator role and an antiforgery token. Disabled colleges reject college-scoped access without deleting their memberships or business records.

For local setup, `bootstrap-platform-admin.ps1` grants the configured `.env` account the `SuperAdmin` role once; it stops if another super administrator already exists. Super administrators are denied legacy college business and college membership endpoints, even if they retain an old global Admin role.

## LO Scores

The React pages at `/scores` and `/tutor-scores` use the college assessment management list. Legacy LOScore Index and Score links redirect to these pages. The `offeringId` query parameter opens the assessment tabs; an optional `assessmentId` selects an assessment within that offering. Manage Assessments links to this workspace for score entry. The server checks college membership and requires an assigned active offering for tutor access.

Under `/api/colleges/{collegeId}/assessments/{assessmentId}/scores`, `PUT batch` accepts a rows array of studentId and scores pairs. Each row must include all outcome mappings exactly once. The whole batch is validated and committed in one transaction. `PUT students/{studentId}/attendance` accepts a required notAttended boolean and retains previously saved scores. Saving scores clears absence. Original totals remain unchanged after retakes. Other students remain editable.

## LO Results

Legacy LOResult Index links open `/results`, `/tutor-results` or `/student-results` according to the original area. Staff views use the college assessment list and score sheets. The student endpoint returns the signed-in student's profile, active enrolments, original assessment totals, attendance and current outcome marks. The displayed overall percentage uses summed original marks divided by summed assessment maxima. Absences count as zero. Missing marks leave the result pending.

`POST /api/colleges/{collegeId}/offerings/{offeringId}/results/students/{studentId}/retakes` requires antiforgery validation and college Admin or assigned Tutor access. Send one outcomeId and a scores array of mappingId and score pairs. Submit all applicable failed mappings and existing final retake results for this outcome together. The API checks the planned assessment count, complete attended scores and the 50% original threshold. It ignores absent assessments in both sums. The first save preserves the original mark. Later saves update the final numeric result in place. See [assessment and grading rules](adr/0005-assessment-results.md).

## School portal

Only an active SuperAdmin who has completed any mandatory password change can access these endpoints. Mutations require antiforgery validation.

- `GET /api/school/colleges` includes an activeAdminCount for each college. It counts active accounts with an active membership and the college Admin role. Disabling a college retains its assignments.
- `PUT /api/school/colleges/{collegeId}` updates the name and code while preserving the college ID, memberships and status. The server normalizes codes to uppercase and rejects duplicates.
- `GET /api/school/administrators` lists Admin assignments across colleges. Each row includes the college ID, account ID, name, email, account status and mandatory password change flag. The college-specific directory remains available.
