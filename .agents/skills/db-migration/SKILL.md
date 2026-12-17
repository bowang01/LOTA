---
name: db-migration
description: Change the LOTA Entity Framework Core model or database migration.
---

Read docs/architecture.md and inspect ApplicationDbContext, relationships and existing migrations. Review generated migration and snapshot for unrelated changes, data preservation and rollback. Application startup applies migrations automatically; verify the database target before running it. Never assume existing records belong to a particular college.
