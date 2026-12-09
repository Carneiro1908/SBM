# SBM — Small Business Manager

SBM is a multi-tenant business management platform for small businesses. It includes a React web application, ASP.NET Core APIs, PostgreSQL databases, and an isolated Python service for cash report processing.

## Project status

This repository is being prepared for community use. Review the [security policy](SECURITY.md), [contribution guide](CONTRIBUTING.md), and license before using it in production. Deployment credentials and cloud resources are not included in this repository.

## Features

- Business workspaces for bakeries, pastry shops, restaurants, grocery stores, and greengrocers.
- Authentication API with JWT sessions, refresh tokens, and optional authenticator-based MFA.
- Business APIs with tenant-scoped data access.
- Inventory, orders, customers, staff, appointments, purchasing, and financial workflows.
- Offline request queue and synchronization in the web application.
- Optional Vertex AI integration for cash report extraction.

## Architecture

The application source is in [`SBM - Small Business Manager/`](SBM%20-%20Small%20Business%20Manager/).

- `frontend/` — React, TypeScript, Vite, and React Query.
- `services/auth-api/` — ASP.NET Core identity and session API.
- `services/bpr-api/` — ASP.NET Core business API.
- `services/restaurant-api/` — restaurant floor and reservation API.
- `services/cash-close-reader/` — isolated Python API for cash report extraction.
- `databases/` — PostgreSQL initialization scripts.
- `infrastructure/` — deployment examples for supported environments.
- `docs/` — architecture, setup, API, and testing documentation.

## Local development

### Requirements

- Docker and Docker Compose
- Node.js 22 for frontend development outside containers
- .NET SDK 10 for API builds and tests
- Python 3.12 for the cash close reader

### Start the application

```bash
cd "SBM - Small Business Manager"
```

Create a local `.env` file with unique values for the variables referenced by `docker-compose.yml`, then run:

```bash
docker compose up --build -d
```

Open the web application at <http://localhost:3000>. The cash close reader health endpoint is available at <http://localhost:8081/health>.

Never commit `.env` files, production configuration, database dumps, or real customer data.

## Documentation

Start with the [documentation index](SBM%20-%20Small%20Business%20Manager/docs/README.md). It links to setup, architecture, API, module, and testing guides.

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a change. Keep API and database tenant boundaries intact, and update the documentation when behavior changes.

## Security

Report vulnerabilities privately as described in [SECURITY.md](SECURITY.md). Do not publish credentials or exploit details in public issues.

## License

No license has been selected yet. Until a license is added, do not assume that the repository grants permission to use, modify, or redistribute the code.
