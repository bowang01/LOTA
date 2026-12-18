# LOTA roles and permissions

## Role scope

LOTA has one school-wide role, `SuperAdmin`, and three college roles, `Admin`, `Tutor` and `Student`. Roles do not inherit permissions from one another. School administrators use separate accounts for college work. LOTA has no separate `PlatformAdmin` or `SchoolSuperAdmin` workspace.

| Action | SuperAdmin | Admin | Tutor | Student |
| --- | --- | --- | --- | --- |
| Create, enable or disable colleges | All colleges | — | — | — |
| Create administrator accounts, assign or revoke the Admin role | All colleges | — | — | — |
| Manage trimesters, qualifications, the course catalogue and offerings | — | Current college | Edit descriptions and learning outcomes for assigned courses only | — |
| Create or import tutor and student accounts, or assign those roles | — | Current college | — | — |
| Find eligible students, manage enrolments and import class lists | — | Current college | Assigned active offerings | — |
| Create assessment types | — | Current college | — | — |
| Manage assessments, record scores and absences, enter and correct final retake marks and view class results | — | Current college | Assigned active offerings | — |
| View personal learning outcome results | — | — | — | Own active enrolments in the current college |
| Change own password | Yes | Yes | Yes | Yes |

Each column shows the permissions of a single role. A tutor's changes to a course description or its learning outcomes affect all offerings of that course. Score locks, retake rules, score limits and restrictions on linked records still apply.

## Multiple colleges and roles

Each `ApplicationUser` has one sign-in account. ASP.NET Core Identity stores the school administrator assignment in `AspNetUserRoles`. Legacy global Admin, Tutor and Student assignments may still exist in the database. They do not grant access to the college APIs.

The server excludes SuperAdmin accounts from college access, membership lists, administrator directories and dashboard counts even if legacy role assignments still exist. The local bootstrap script rejects promotion of accounts with college memberships or legacy business roles. Review historical conflicts before removing assignments, especially if a membership is referenced by teaching, enrolment or score records.

A `CollegeMembership` links a user ID to a college ID. Each `CollegeMembershipRole` adds one role to that membership. The account, college and membership must all be active.

For example, a person can hold both Admin and Tutor roles in IT and only the Student role in another college. In IT, they can switch between the administrator and tutor workspaces. In the other college, they can view only their own results. Members without a role retain account functions until an administrator assigns a college role.

### Switching workspaces

Switching roles changes the pages and navigation. The server checks all active roles in the selected college. For example, the tutor workspace lists only assigned offerings, but a tutor who also holds Admin in that college retains Admin permissions on shared management endpoints.

The browser tab remembers the selected college per account and the selected role per account and college. On refresh, the portal checks these preferences against current server data. It selects the first available option in this order.

1. The role required by a direct page link, if the user holds it.
2. The role previously selected in that college.
3. The first available role in the order Admin, Tutor, Student.

Page links do not identify a college. Check the college shown in the header after switching workspaces.

### Editing accounts and removing roles

Account details and passwords are shared across the school. College administrators cannot directly edit accounts shared across colleges or roles. Removing a role preserves the account and all other roles. Reassign active teaching assignments before removing Tutor and resolve active enrolments before removing Student. Removing the last role leaves a membership with no college permissions.

## Assigning roles and troubleshooting access

1. A SuperAdmin uses **Manage Colleges** to create a college, edit its name and code, or change its status. In **College Administrators**, select an active college and create an administrator or assign an existing account by email. **Remove Role** revokes Admin in the selected college only. The confirmation warns when the college would lose its last active administrator.
2. In **Manage Tutors** or **Manage Students**, a college Admin creates an account or assigns an existing one. Use the original email address when adding a role to an existing account. Users must change temporary passwords at first sign-in.
3. Assign tutors to course offerings and enrol students. Course and result lists can be empty until these links exist.
4. If a feature is missing, check the selected college and role, then verify that the account, college and membership are active. Check teaching assignments and enrolments. Do not add global roles to resolve college access issues.

## SuperAdmin dashboard

The dashboard counts all colleges, enabled colleges and active administrator assignments in enabled colleges. An active account with active Admin memberships in two enabled colleges counts twice. Accounts awaiting a password change are included and labelled in the directory. **Administrator Coverage** lists enabled colleges that have no active administrator.

Use `/colleges` to search by name or code and filter by status or missing administrator coverage. The **Manage** link opens `/college-admins` filtered to that college. The directory includes disabled colleges so administrators can review retained assignments. New assignments require an enabled college.

## Implementation and verification

- `SchoolAdministrationController` and `RequireSuperAdminFilter` enforce school permissions. `CollegeAccessService`, `CollegeAuthorizationFilter` and the business controllers enforce college permissions. `LegacyCollegeGuard` restricts legacy business endpoints.
- `GET /api/auth/me` returns the signed-in identity and global roles. `GET /api/colleges` returns college memberships and their roles. The frontend uses these selections for navigation. The server authorizes each request.
- Run `dotnet test LOTA.sln` to check server permissions. With the local Docker frontend running, open the `frontend` directory and run `npm ci` followed by `npm run test:roles`. The browser tests use Playwright Core with Microsoft Edge by default. Set `BROWSER_CHANNEL` to use another installed Chromium browser channel. The tests mock API responses and require no local credentials or business records.
