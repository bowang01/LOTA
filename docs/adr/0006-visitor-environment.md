# 0006: Visitor data isolation

Status: Implemented in the main LOTA application and Compose deployment.

The public demo page offers three shared test accounts for the existing College Admin, Tutor and Student workspaces. The visitor API prefix selects a separate EF Core model and cookie scheme before authentication. The model maps all visitor tables, including Identity tables, to `lota_visitor` in the same database as the application's regular `dbo` tables. A visitor login only authorizes requests on the visitor prefix. The prefix supports the college APIs and sign-in flow. Email delivery is disabled for visitor requests. Visitors share the same fictional data.

The visitor worker checks a schema ownership marker before rebuilding an existing schema. A database application lock serializes resets. The worker rebuilds and seeds the visitor tables in one transaction at midnight in `Pacific/Auckland`, catches up at startup, and refreshes the schema when its generated table definition changes. Regular requests continue using `dbo` while the demo is prepared.

Moving from the earlier `LOTA_Visitor_Demo` catalog provisions fresh fictional records in `lota_visitor`. Visitor edits in the old catalog are discarded from the demo experience. The old catalog is retained untouched, so rolling back the application restores its original visitor connection and reset process. Production schema changes continue to use the existing EF Core migration history in `dbo`.
