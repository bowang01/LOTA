# College tutor management

Accepted and implemented on 2026-12-18.

## Context

Identity stores a single name, email and credential for each person. A college administrator can manage Tutor assignments in one college. Changing credentials on a shared account would affect access in other colleges and roles.

## Decision

The React page at `/tutors` uses the authorized college workspace. The management roster requests inactive accounts explicitly. Course assignment and dashboard queries keep their active-only default.

Only an active tutor with a single college membership and no other roles can be edited here. The server checks those constraints again during the update transaction. Password changes require a new password at the next sign-in.

Single and batch removal delete only Tutor assignments in the current college. A missing assignment or an active course offering blocks the entire batch. Other memberships, accounts, and historical records remain intact.

Excel import creates new accounts independently for each valid row. Existing emails must be assigned explicitly. When SMTP and a trusted FrontendOrigin are configured, the application emails a password setup link. For deployments outside local development, configure FrontendOrigin to the public HTTPS frontend origin.

## Consequences

Shared tutors need an account-level process to update their profile. If invitation delivery is unavailable, the import report advises the administrator to set a temporary password through Edit. Reimporting an existing email does not reset its credentials.
