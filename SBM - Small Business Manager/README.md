# SBM application

This directory contains the SBM application: a React web client, ASP.NET Core APIs, PostgreSQL schemas, a Python cash report reader, and deployment examples.

## Services

- `frontend/` — React 18, TypeScript, Vite, React Query, and PWA support.
- `services/auth-api/` — user authentication, sessions, MFA, and business permissions.
- `services/bpr-api/` — shared bakery, pastry, restaurant, grocery, and greengrocer business API.
- `services/restaurant-api/` — restaurant floor plans and reservations.
- `services/cash-close-reader/` — isolated Python service for cash report extraction.
- `databases/` — PostgreSQL initialization scripts for each service.
- `infrastructure/` — reusable deployment examples. Replace every example value before use.

## Documentation

See [`docs/README.md`](docs/README.md) for the documentation index, including setup, architecture, API contracts, and validation guidance.

## Local development

Run the application from this directory. Create a local `.env` file containing the variables referenced by `docker-compose.yml`, then run:

```bash
docker compose up --build -d
```

The web application is served on port 3000. The isolated cash close reader is available on port 8081. Database ports are bound to loopback in the local Compose configuration.

Use only generated test data and unique local credentials. Do not copy production data into a development environment.
