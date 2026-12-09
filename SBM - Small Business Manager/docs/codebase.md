# Codebase map

The Git repository root contains CI workflows and project-wide guidance. The application is in `SBM - Small Business Manager/`.

## Application layout

```text
frontend/                 React application and tests
services/auth-api/        Identity and session API
services/bpr-api/         Shared business API
services/restaurant-api/  Restaurant floor and reservation API
services/cash-close-reader/ Isolated document extraction service
services/tests/           .NET service tests
databases/                PostgreSQL initialization scripts
infrastructure/           Deployment examples
marketing-site/           Static product site
docs/                     Developer and product documentation
```

## Common change paths

| Change | Relevant files |
| --- | --- |
| Frontend page or data query | `frontend/src/apps/`, `frontend/src/core/api/`, and the corresponding query module. |
| Authentication or permissions | `services/auth-api/Endpoints/`, `Services/`, `Models/`, and `Data/`. |
| Business API behavior | `services/bpr-api/Endpoints/`, `Services/`, `Models/`, and `Data/`. |
| Restaurant tables or reservations | `services/restaurant-api/` and `frontend/src/apps/restaurant/`. |
| Schema change | Owning API entity and `DbContext`, matching `databases/*/init.sql`, and idempotent startup migration. |
| Cash report parsing | `services/cash-close-reader/` and its tests. |
| Deployment example | `infrastructure/` and `.github/workflows/`; use placeholders for all operator-specific settings. |

## Request flow

`frontend/src/App.tsx` selects the route. Pages call React Query hooks, which use the shared HTTP client. The API authenticates the request, checks business access, and delegates to a domain service. That service reads or writes only its own database.

See [architecture.md](architecture.md), [backend.md](backend.md), and [frontend.md](frontend.md) for the service and framework details. See [testing.md](testing.md) for local validation commands.
