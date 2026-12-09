# API test coverage

Automated service tests live under `services/tests/`. They exercise authentication, user and business authorization, request validation, and representative business workflows using isolated test databases.

Frontend API query and offline behavior is covered by colocated Vitest tests under `frontend/src/`.

## Coverage limits

- Unit and integration tests do not verify cloud IAM, DNS, TLS certificates, container registry access, or remote deployment.
- In-memory database tests do not replace validation against the production PostgreSQL version.
- A passing test suite does not establish that every endpoint has a negative authorization test.

When adding an endpoint, cover success, validation failure, unauthenticated access, insufficient permissions, cross-tenant access, and persistence behavior where applicable. Add frontend tests for cache invalidation and offline replay when a query or mutation changes.

See [testing.md](testing.md) for the commands used to run the current checks.
