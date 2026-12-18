# LOTA development guide

LOTA is an ASP.NET Core 8 MVC application being migrated to a React/TypeScript frontend and a college-scoped multi-tenant backend. A user may belong to multiple colleges. Existing MVC endpoints are legacy and must not be assumed tenant-isolated.

## Project map

- `LOTAWeb`: MVC, Identity, routing and HTTP endpoints.
- `LOTA.Service`: business services; `LOTA.DataAccess`: EF Core, repositories and migrations.
- `LOTA.Model`: entities and DTOs; `LOTA.Test`: xUnit tests.
- Read `docs/architecture.md`, `docs/domain-model.md`, `docs/api-conventions.md`, and `docs/development.md` for context.

## Documentation

- Write all project documentation in English, including new files and updates to existing guides, architecture decisions, and local setup notes.
- See [Roles and permissions](docs/roles.md) for role scope, assignment, and access checks.

## Changes and verification

- Preserve existing behaviour until its replacement is explicitly migrated. Do not represent legacy endpoints as tenant-safe.
- For tenant-scoped work, authenticate the user, verify active college membership server-side and constrain reads, writes and related entities to that college. Never trust a client-supplied college ID as authorization. Test cross-college access and multi-college membership.
- Keep secrets and real student data out of source control. Do not connect to production or execute migrations against it as part of development.
- Startup currently applies EF migrations automatically. Review schema and data migrations carefully, including existing data and rollback, before introducing them.
- Use `dotnet build LOTA.sln` and `dotnet test LOTA.sln` as appropriate; report failures or unavailable dependencies. Test UI and API changes at their relevant boundaries.
- Record significant decisions in `docs/adr/`; distinguish implemented behaviour from proposed design.
