# Backend services

The backend is organized around service ownership. Authentication and business records are stored in separate PostgreSQL databases; the APIs do not issue cross-database queries.

## Request lifecycle

Endpoints under `Endpoints/` bind HTTP requests, validate DTOs, apply authorization policies, and call domain services. Domain behavior belongs in `Services/`. EF Core entities and mappings live in `Models/` and `Data/`.

The Auth API owns accounts, credentials, sessions, MFA, roles, and business-access grants. The BPR API owns business operations. The restaurant API owns floor plans and reservations. The cash close reader is an isolated document-processing service with no database access.

## Database initialization

Each service owns its schema and initialization scripts. A schema change should update the entity, `DbContext`, initialization SQL, and idempotent startup migration for that service. Keep migrations safe to run on every startup and avoid destructive changes to existing tenant data.

## Authorization and errors

Authorize the user and business before querying business data. Include the authorized business identifier in all reads and writes. Map expected validation and not-found conditions to appropriate HTTP responses. Log unexpected exceptions with a trace identifier while keeping stack traces and sensitive values out of the response and logs.

## Local checks

Use the service test project and the relevant API build commands from [testing.md](testing.md). Compose configuration validation checks syntax only; it does not prove that the services can reach production dependencies.
