# API reference

The services expose ASP.NET Core Minimal APIs. Endpoint definitions and request DTOs are the source of truth; OpenAPI is available when the service is running in a development environment.

## Shared conventions

- Authenticated requests use `Authorization: Bearer <access-token>`.
- Refresh tokens are stored in an HTTP-only, secure cookie by the Auth API.
- Business routes include a business identifier. The API must verify that the authenticated user may access that business and filter every query by the same identifier.
- Entity identifiers are UUIDs unless the route explicitly documents another type. Dates use ISO 8601.
- Validation errors use `ValidationProblemDetails`; unexpected errors return `ProblemDetails` and a trace identifier. Exception details belong in protected server logs, not client responses.
- `/health/live` checks process availability and `/health/ready` checks required dependencies. Individual services may expose additional health routes.

## Auth API

All identity routes use the `/api/auth` prefix.

| Method | Route | Purpose |
| --- | --- | --- |
| `POST` | `/login` | Authenticate a user and begin an MFA challenge when required. |
| `POST` | `/authenticator/setup` | Begin authenticator enrollment for a valid challenge. |
| `POST` | `/authenticator/verify` | Verify a one-time code and complete authentication. |
| `POST` | `/register` | Public registration is disabled. |
| `POST` | `/marketing-access` | Optional shared demo login; disabled unless a server-side token and dedicated account are configured. |
| `POST` | `/refresh` | Rotate the refresh token in the HTTP-only cookie. |
| `POST` | `/logout` | Revoke the current refresh token and clear the cookie. |

Profile and business-access routes are defined in `services/auth-api/Endpoints/UserEndpoints.cs`. Administrative routes require a platform administrator. Account deletion and business deletion use a scheduled retention period; see the endpoint and service implementations for current behavior.

The marketing access token is a bearer credential: anyone who obtains the link can sign in as the configured demo account. That account is explicitly barred from platform administrator status by the login service, but its business permissions still apply. Use a dedicated demo account with no sensitive data, and rotate the token if the link is shared beyond its intended audience.

## Business API

The BPR API routes are defined in `services/bpr-api/Endpoints/`. They cover business settings, products, inventory, customers, orders, staff, services, appointments, purchasing, production, waste, financial records, and notifications. Most routes are scoped under `/api/bpr/{businessId}`. Public catalogue and availability routes are intentionally limited to the business identifier in the route.

The restaurant API is isolated in `services/restaurant-api/` and manages restaurant floor plans, tables, and reservations. Grocery deployments use an isolated instance of the business API and a separate database.

## Tenant authorization

Treat every route parameter and request identifier as untrusted input. Authorize the requested business before reading or writing data, then include its identifier in each database query. Return `404` for resources belonging to another tenant where the endpoint uses that policy. Never query across the Auth, BPR, restaurant, or grocery databases.
