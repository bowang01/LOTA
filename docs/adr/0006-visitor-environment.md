# 0006: Visitor data isolation

Status: Implemented in the main LOTA application and Compose deployment.

The main login page offers three shared test accounts for the existing College Admin, Tutor and Student workspaces. The visitor API prefix selects a separate database and authentication scheme before authentication. A visitor login only authorizes requests on that prefix. The prefix supports the college APIs and sign-in flow. Email delivery is disabled for visitor requests. The database contains fictional, shared data and is not a privacy boundary between visitors.

The app uses a fixed visitor catalog on the existing SQL Server. Startup checks that the primary catalog and the visitor catalog are different. The visitor worker checks the database ownership marker before rebuilding an existing database. The worker pauses visitor requests while it restores data at midnight in `Pacific/Auckland` and catches up at startup. It leaves the main endpoints available during that operation.
