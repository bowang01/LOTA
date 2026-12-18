# College tenancy review

Reviewed on 18 December 2026 at `f37ad2d` on `feature/college-multitenant`. The range `4492efd..f37ad2d` covers the tenancy foundation, React migration and school administration changes. Its 124 changed files include generated EF migration snapshots. Recommendations below are proposals.

## What changed

One school shares a SQL Server database and schema. Each college is a tenant. Accounts, passwords and identity profiles are shared across the school. Academic records and teaching permissions belong to a college.

| Area | Implemented behaviour | Main references |
| --- | --- | --- |
| Membership | A user can hold multiple roles in one college and different roles in another. A membership alone grants no teaching role. | [Domain model](domain-model.md), [EF model](../LOTA.DataAccess/Data/ApplicationDbContext.cs) |
| Administration | Global SuperAdmin manages colleges and college Admin assignments through `/api/school`. Business membership queries exclude SuperAdmins, including those with leftover membership rows. College Admin manages staff, students and academic operations within that college. | [Role matrix](roles.md), [school API](../LOTAWeb/Controllers/Api/SchoolAdministrationController.cs) |
| Enforcement | College APIs check the active account, college, membership and permitted roles. Individual actions check related records, tutor assignments and student enrolment as applicable. A route college ID selects the scope and carries no authority on its own. | [Access service](../LOTA.DataAccess/Data/CollegeAccessService.cs), [authorization filter](../LOTAWeb/Controllers/Api/CollegeAuthorizeAttribute.cs) |
| Data integrity | Six migrations introduce memberships, initialize existing data in IT, backfill ownership, scope uniqueness, enforce ownership and consolidate school roles. SQL Server adds 12 ownership checks and 17 composite foreign keys. These constraints check relationships independently of caller permissions. | [Migrations](../LOTA.DataAccess/Migrations), [ownership constraints](../LOTA.DataAccess/Migrations/20261217083000_EnforceCollegeOwnership.cs) |
| Client | React, TypeScript and Mantine provide the school portal, dashboards, academic management, enrolment, assessments, LO Scores and LO Results. The browser tab remembers the college per account and workspace role per college. | [Portal](../frontend/src/Portal.tsx), [API conventions](api-conventions.md) |
| Compatibility | Migrated URLs redirect to React. Guarded legacy MVC and global Admin business routes block writes. Some reads remain possible with matching permissions when exactly one college exists. Even a disabled second college counts. These routes lack tenant isolation. | [Routing](../LOTAWeb/Program.cs), [legacy guard](../LOTAWeb/Middleware/LegacyCollegeGuard.cs) |

For example, an Admin in IT who is only a Student in another college can manage IT courses and view their own results in the second college. Selecting Student in a college where the account also holds Admin changes the displayed workspace. The server still considers all assigned roles in that college. Use a student-only membership when testing student permission boundaries.

## Verification at the reviewed revision

- The .NET solution built and 60 of 60 tests passed. The frontend production build, lint and browser role suite passed.
- The [browser suite](../frontend/tests/roles.mjs) exercises account and college switching, role revocation, school administration and mandatory password changes with mocked APIs. [Workspace tests](../LOTA.Test/CollegeWorkspaceTests.cs) exercise controller logic using SQLite. Direct controller calls skip the HTTP pipeline, and SQLite schema creation skips SQL Server migration SQL.
- A read-only local Docker database check found two active colleges, all 12 ownership checks enabled and trusted, no disabled or untrusted foreign keys, and no SuperAdmin memberships. Two active memberships had no roles. Confirm whether these are pending assignments before granting access. This snapshot describes one local installation.

## Recommended sequence

### 1. Verify isolation through real HTTP and SQL Server before wider rollout

Add a CI job that migrates a disposable SQL Server database, starts ASP.NET Core and signs in through the normal cookie and antiforgery flow. Use synthetic accounts and two colleges. Keep the existing fast tests for individual rules.

| Test | Acceptance criterion |
| --- | --- |
| Same account holds Admin in A and Student in B | A management succeeds. B management is denied. Only the account's own enrolled results are visible in B. |
| Substitute a B course, offering, assessment or student ID into an A request | No B data is returned. A mixed batch fails without changing either college. |
| Revoke a role or disable membership or college while the cookie remains valid | The next protected request loses the affected access. Unaffected memberships still work. |
| Use SuperAdmin on a college business route, including with a historical membership | Access is denied. School management still works. |
| Insert inconsistent ownership directly into the test database | SQL Server rejects missing ownership and cross-college references. A scoped course code can repeat across colleges but cannot repeat within one college. |

### 2. Resolve grading discrepancies before relying on final results

Update after this review: [assessment and grading rules](adr/0005-assessment-results.md) supersede the behaviour described below.

The [single-mark retake and results retake](../LOTAWeb/Controllers/Api/CollegeScoresController.cs) enforce different conditions. The workspace tests show that a 40/100 mark can be retaken through the single-mark action while the results action rejects a 40% course total. The latter also checks attendance, previous retakes and completeness of failed mappings. The single-mark action can accept another attempt if the active retake still scores below 50%.

Confirm whether the school intends separate policies. Encode the decision in shared server rules and expose eligibility and reasons to the UI. Test below and exactly at 50%, absence, missing marks, repeated attempts and a passing aggregate with a failed outcome. The [results page](../frontend/src/OfferingWorkspace.tsx) currently labels the aggregate as “Course Passed” even when an outcome fails. Distinguish original totals, current marks and final course status consistently across results, score sheets and dashboards.

### 3. Protect administrative changes and academic history

- [Removing a college administrator](../LOTAWeb/Controllers/Api/SchoolAdministrationController.cs) can leave a college without an active Admin. Decide whether this is allowed for active colleges. If prohibited, enforce the rule transactionally and test concurrent removals. Otherwise show unassigned colleges in the school portal.
- [Deleting a trimester or offering](../LOTAWeb/Controllers/Api/CollegeWorkspaceController.cs) can delete enrolments, assessments and grades after consistency checks. Prefer archival for graded offerings. Record the actor, college, affected identifiers, action, time and reason for role changes, grade corrections and destructive actions. Restrict audit access and avoid copying student profiles into logs.
- Review roleless memberships and residual school administrator memberships after upgrades. The [IT initialization](../LOTA.DataAccess/Migrations/20261217050000_InitializeItSchool.cs) creates memberships for existing users. A local cleanup does not change upgrade behaviour on other installations.

### 4. Make releases and legacy retirement predictable

Startup currently applies migrations. The IT initialization and [SuperAdmin consolidation](../LOTA.DataAccess/Migrations/20261217120000_ConsolidateSuperAdmin.cs) do not support automatic downgrade. Rehearse an upgrade from a synthetic legacy database and a backup restore. Move migration execution into a controlled deployment step. Compare ownership counts, orphaned references and administrator assignments before opening traffic.

Inventory remaining MVC and global Admin routes. Test redirects and denials with one college, two colleges and a disabled second college. After confirming replacement coverage, retire legacy business endpoints independently of college count. Keep required Identity flows available. Consolidate repeated offering and membership checks into shared authorization services as controllers change.

### 5. Measure page costs as colleges grow

The results page loads a score sheet per assessment. The Admin dashboard refreshes full lists to compute counts. Measure request count, payload size and response time against representative class sizes. Add college-scoped summaries and paginated queries where measurements justify them. Verify that tutor summaries remain assignment-scoped and student summaries remain personal.
