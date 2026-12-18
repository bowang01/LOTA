# Architecture

## Current system

The React and TypeScript client uses Mantine and same-origin ASP.NET Core Identity cookies. The frontend container serves the client on port 3000 and proxies API and Identity requests to LOTAWeb. The backend uses EF Core with SQL Server and applies migrations on startup.

## Authorization

See the [role matrix and assignment guide](roles.md) and [college tenancy decision](adr/0001-college-tenancy.md). SuperAdmin manages colleges and their administrators. College business APIs require active college membership, an applicable college role and checks on the requested records. The portal remembers valid workspace selections per user in the browser tab. The server rechecks access on each request.

## Legacy endpoints

See the [multi-tenant review](multi-tenant-review.md) for the implementation scope, verification results and recommended follow-up work.

Migrated page URLs redirect to the React client. Remaining MVC business pages and the global Admin API still depend on legacy roles and are not tenant-isolated. LegacyCollegeGuard blocks school administrators from college APIs and legacy business routes. It restricts remaining legacy business endpoints to a matching membership in the sole college, blocks writes and denies access while a password change is required. Multiple colleges disable these legacy business endpoints. See [API conventions](api-conventions.md) for current routes and limits.
