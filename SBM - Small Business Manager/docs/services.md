# Supporting services

## Auth API

`services/auth-api/` manages identity, passwords, MFA, access and refresh tokens, roles, and business-access grants. It owns the Auth database.

## BPR API

`services/bpr-api/` manages shared business workflows for bakeries, pastry shops, grocery stores, greengrocers, and restaurants. It owns its business database and enforces tenant scoping on every business operation.

## Restaurant API

`services/restaurant-api/` owns restaurant-specific floor plans, tables, and reservations in a separate database.

## Cash close reader

`services/cash-close-reader/` accepts supported point-of-sale reports and returns an extraction draft. It has no database connection. See its [service guide](../services/cash-close-reader/README.md).

## Fiscal engine

`services/fiscal-engine/` is archived and is not part of the active application build or deployment. See its README before making changes.

## Communication

Services communicate through documented HTTP APIs. Keep credentials in the runtime environment, use explicit timeouts, and handle downstream errors without treating an accepted request as a completed external action.
