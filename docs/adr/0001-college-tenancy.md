# 0001: College tenant boundary

Status: College memberships and scoped business APIs implemented; legacy business endpoints remain restricted during replacement.

## Context

LOTA originally used global Identity roles without college data isolation. The school needs separate college workspaces. One user may belong to several colleges. The new client is React with TypeScript.

## Decision

Treat a college as the tenant boundary. Store user-to-college membership independently of a single user college field. A user can hold different roles in different colleges and multiple roles in one college. Resolve the active college on the server and verify membership on every tenant-scoped request. Scope reads, writes and related-entity validation to that college. Migration must include isolation tests for direct IDs and cross-tenant relationships.

`SuperAdmin` is the school-wide administrator and manages colleges and their administrators. College `Admin` is scoped to a membership in a specific college. Super administrator accounts are separate from college administrator accounts; an old global Admin claim does not grant college administration.

## Alternatives and consequences

A single college ID on the user cannot represent multi-college membership. Client-side filtering cannot protect data. The implementation uses the existing shared database and Identity user IDs, with college ownership on business data and college-scoped APIs. Existing global roles and MVC routes are not evidence of isolation. The user selected `it school` (`IT`) for existing data. New users need an explicit membership assignment.
