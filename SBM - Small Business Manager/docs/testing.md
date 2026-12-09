# Testing and validation

Run checks from the directory relevant to the change. These commands exercise local code; they do not prove that a cloud deployment is available.

## Frontend

From `SBM - Small Business Manager/frontend/`:

```bash
npm ci
npm test
npm run build
```

## Backend

From the repository root:

```bash
dotnet build "SBM - Small Business Manager/services/auth-api/SBM.AuthApi.csproj"
dotnet build "SBM - Small Business Manager/services/bpr-api/SBM.BprApi.csproj"
dotnet build "SBM - Small Business Manager/services/restaurant-api/SBM.RestaurantApi.csproj"
dotnet test "SBM - Small Business Manager/services/tests/SBM.ServiceTests.csproj"
```

## Compose configuration

Validate the sample deployment configuration after supplying the expected example environment file:

```bash
docker compose --env-file "SBM - Small Business Manager/infrastructure/gcp/deploy/.env.example" -f "SBM - Small Business Manager/infrastructure/gcp/deploy/docker-compose.yml" config --quiet
```

Compose configuration validation checks parsing and interpolation. It does not start containers, connect to databases, verify cloud IAM, or confirm external services.

## Test design

For API changes, cover success, invalid input, unauthenticated access, insufficient permissions, cross-tenant access, and persistence behavior. Use isolated test databases and synthetic data. For frontend mutations, verify query invalidation and any offline replay behavior.

For deployment changes, inspect workflow permissions, review the infrastructure plan, and run integration checks only in a dedicated non-production environment. Do not use production customer data in tests.
