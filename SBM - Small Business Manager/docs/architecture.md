# System architecture

SBM is a multi-tenant web application composed of a browser client, independently deployed APIs, and a database owned by each service.

```mermaid
flowchart LR
    Browser[React web app] --> Edge[Reverse proxy]
    Edge --> Auth[Auth API]
    Edge --> BPR[BPR API]
    Edge --> Restaurant[Restaurant API]
    Auth --> AuthDB[(Auth database)]
    BPR --> BPRDB[(Business database)]
    Restaurant --> RestaurantDB[(Restaurant database)]
    Browser --> Reader[Cash close reader]
    Reader --> Vertex[Vertex AI, optional]
```

## Service ownership

- The Auth API owns users, credentials, refresh tokens, roles, and business-access grants.
- The BPR API owns bakery, pastry, grocery, greengrocer, and shared restaurant business data.
- The restaurant API owns floor plans, tables, and reservations.
- The cash close reader processes supplied documents and has no direct database connection.
- The frontend owns presentation state and communicates with APIs through shared clients and React Query hooks.

## Data and tenant boundaries

Each API reads and writes only its own database. Cross-service workflows use explicit HTTP APIs. Business queries must be scoped by the authenticated business identifier. Tenant identifiers supplied by clients are never sufficient authorization by themselves.

## Request flow

1. The browser sends an API request through the reverse proxy.
2. The Auth API issues access tokens and rotates refresh tokens; other APIs validate access tokens.
3. Middleware resolves the caller's business access and rejects unauthorized requests.
4. An endpoint validates input and invokes a domain service.
5. The service uses its owning `DbContext` and returns a response without exposing internal exception details.

## Deployment

The repository includes Docker Compose and cloud infrastructure examples. Each operator supplies a separate cloud project, service accounts, secret values, domains, and remote Terraform state. Do not commit deployment-specific resource identifiers or state files.
