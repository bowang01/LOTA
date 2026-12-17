# Architecture

## Current system

`LOTAWeb` hosts ASP.NET Core MVC, Razor and ASP.NET Core Identity. `LOTA.Service` provides business services backed by repositories and `ApplicationDbContext` in `LOTA.DataAccess`. SQL Server is configured in `LOTAWeb/Program.cs`. The application applies EF Core migrations at startup. Admin, Tutor and Student MVC areas use Identity roles. The existing system has no college-level tenant isolation.

## Target direction

A React/TypeScript frontend communicates with a backend API. A college is a tenant; a user can belong to more than one college. Authorization must resolve and validate membership on the server and apply the selected college to all tenant-owned data operations. Role scope, shared reference data, tenant switching, authentication mechanism and legacy data assignment need design and verification before implementation. See `adr/0001-college-tenancy.md`.

During migration, a temporary guard restricts the legacy `/Admin`, `/Tutor`, `/Student` and `/api/admin` paths to a matching role in the sole college, rejects legacy writes and returns 503 if more than one college exists. Platform and school super administrators cannot use these paths or the college membership API. It is a transition safeguard, not a substitute for partitioning business records or a complete audit of all paths. Until every access path is protected and tested, the system must not be exposed as a multi-tenant application.
