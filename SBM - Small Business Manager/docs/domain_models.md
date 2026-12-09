# Domain models

Each API owns its entities and database schema. The names below describe the main concepts; the C# models and database initialization scripts define the current fields and constraints.

## Identity domain

- `User` stores account identity, password hash, status, and MFA state.
- `Role` defines an authorization role.
- `BusinessType` identifies a supported business workspace.
- `UserBusinessAccess` grants a user access to a business and role.
- `RefreshToken` stores a hashed, revocable session renewal token.
- `AccountTierDefinition` stores account plan metadata.
- `BillingPayment` stores billing status and provider references, not payment card details.

Identity data belongs to the Auth database.

## Business domain

The BPR API models businesses and settings, products and categories, inventory and movements, customers, orders and line items, staff, services and appointments, suppliers and purchase orders, production plans, waste records, notifications, and financial transactions.

Every business-owned entity must carry or resolve to the owning business identifier. Enforce that relationship in the database and in API queries.

## Restaurant domain

The restaurant API models a restaurant floor, tables, and reservations. It owns a separate database. Validate that every reservation and table belongs to the same restaurant before reading or mutating either record.

## Cross-service references

Use stable identifiers and explicit HTTP contracts when one service needs information from another. Do not add foreign keys or SQL joins across service databases.
