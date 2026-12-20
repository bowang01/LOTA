# Development

The solution targets .NET 8 and uses SQL Server. Configuration is provided through ASP.NET Core configuration and environment variables; `.env.example` documents Docker variables. Do not commit secrets.

From the repository root:

```sh
dotnet restore LOTA.sln
dotnet build LOTA.sln --no-restore
dotnet test LOTA.sln --no-restore
```

## Docker

Install Docker Desktop, copy `.env.example` to `.env`, and replace the example passwords. Create the external network once with `docker network create proxy` (skip this if it already exists). Then run:

```sh
docker compose up --build -d
docker compose ps
docker compose logs -f
```

The React frontend is at `http://localhost:3000`; the existing MVC application is at `http://localhost:8080`. The frontend proxies Identity and API requests to the backend under the same origin. SQL Server is accessible to the backend over the Compose network and persists in the existing `lota_sql_data` volume. Use `docker compose down` to stop services; do not add `-v` if you want to retain the database. A fresh deployment needs both administrator email and password configured to bootstrap a new `SuperAdmin`. Startup preserves existing accounts and ignores the obsolete `ADMIN_FORCE_RESET` flag. See the [role guide](roles.md). For an existing local account without college memberships or legacy business roles, `bootstrap-platform-admin.ps1` can assign that role; super administrators cannot use the legacy college business endpoints. College administration and business isolation are still in progress.

For a local database client, connect to `127.0.0.1` on port `1433` using SQL Server authentication, user `sa`, the `MSSQL_SA_PASSWORD` from `.env`, and database `LOTA_db`. Accept/trust the server certificate in the client. To avoid a local port conflict, set `MSSQL_HOST_PORT` in `.env` and recreate the SQL Server container. This port is bound to the local machine only.

The application applies EF Core migrations on startup. Check the database target and back up existing data before starting against an existing database. The external `proxy` network and backend port remain in place for the existing Hostinger deployment. Publishing the React frontend externally requires configuring the deployment's reverse proxy and HTTPS; it is not switched over automatically.

The college uniqueness migration adds unique indexes for course codes, qualification/type names, trimester, offering, enrolment and assessment-score combinations within a college. Check and resolve duplicates in an existing database before applying it; otherwise migration will fail rather than discard records.

For frontend work outside Docker, run `npm ci` and `npm run dev` in `frontend`; the development server proxies API and legacy portal routes to the backend HTTP launch profile at `http://localhost:5002`. The React login and auth API use the same-origin Identity cookie; password recovery remains on the legacy portal. The `auth-smoke-test.ps1` script exercises local login, logout and CSRF handling using the admin credentials in `.env` against `http://localhost:3000`.

## Visitor environment

The visitor deployment provides three public test accounts and fictional courses, assessments and grades. Visitors sign in to the existing Admin, Tutor and Student workspaces. All visitors share the data and can change or delete it. Do not enter real or sensitive data. The shared password is `VisitorDemo!2026` and the email addresses are `admin@visitor.lota.test`, `tutor@visitor.lota.test` and `student@visitor.lota.test`.

The demo seed includes 12 courses, 15 offerings, 5 trimesters, 4 qualifications, 4 tutors and 24 students. The active trimesters are in 2026 and each has offerings. Courses have one to five learning outcomes. The Tutor account has six assigned offerings with a mix of populated and empty gradebooks. The Student account has six courses covering a pass, a completed retake, an absence, incomplete assessment results, marks below the overall threshold, and two failed assessments for the same learning outcome despite an overall mark above the threshold. In Programming Fundamentals (DEMO105), the tutor can record both LO1 retake marks together.

Choose **Try the demo** on the public homepage to open `/demo` and select a visitor role. The regular Compose deployment enables the demo. Visitor and regular data use the same `LOTA_db` database. Visitor users and business records live in the `lota_visitor` SQL schema and use a separate authentication cookie. Regular data uses the existing `dbo` tables. A reverse proxy in front of the API must send `/visitor/api/*` to the same backend as `/api/*`. The bundled frontend proxy already does this.

The Hostinger workflow deploys the regular LOTA project. The application creates the visitor schema using its existing database connection. For a custom deployment, set `Visitor__Enabled=true` to enable it. The app seeds new fictional data in the schema on the first deployment of this change. The earlier `LOTA_Visitor_Demo` catalog is retained for rollback. Stop the earlier standalone visitor project and disable its host timer if either was installed.

The app refreshes visitor data at 00:00 in `Pacific/Auckland`, including daylight saving time. If the app was down at midnight, the next startup refreshes expired data. Requests to the visitor workspace may return a temporary error during reset, and visitors may need to sign in again. To validate a running deployment, run `node frontend/tests/visitor-live.mjs`. See [the visitor environment decision](adr/0006-visitor-environment.md).

The optional `SqlServerHttpTests` test creates and deletes a uniquely named database on SQL Server at `127.0.0.1:1433`. Start the Docker frontend on port 3000, install frontend dependencies and Microsoft Edge, and set `LOTA_TEST_SQL_PASSWORD` in the test process to the local SQL Server SA password. Run `dotnet test LOTA.Test --filter FullyQualifiedName~SqlServerHttpTests`. It starts a separate local backend with synthetic users, routes the browser's API traffic to it, and never uses the application's existing database. Without the password the test is reported as skipped. Use a local development SQL Server only.
