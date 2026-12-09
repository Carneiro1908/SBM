# Local setup

## Requirements

- Docker Engine or Docker Desktop with Docker Compose
- Node.js 22 for frontend development outside containers
- .NET SDK 10 for API builds and tests
- Python 3.12 for the cash close reader

## Configure environment

Run commands from `SBM - Small Business Manager/`. Create an ignored `.env` file with local-only values for the variables referenced by `docker-compose.yml`. Use unique passwords and a random JWT signing key. Do not use production values, real customer data, or cloud credentials in a local environment.

## Start the application

```bash
docker compose up --build -d
```

Open the frontend at <http://localhost:3000>. The cash close reader health endpoint is at <http://localhost:8081/health>. Database ports are bound to loopback in the local Compose configuration.

To stop containers and preserve database volumes:

```bash
docker compose down
```

Removing volumes permanently deletes local database data:

```bash
docker compose down -v
```

## Cloud deployment examples

The Terraform and workflow files are templates. Before using them, configure a cloud project, a least-privilege service account, identity federation or short-lived credentials, state storage, network access, and application secrets. Review every plan and workflow permission before applying changes. Never copy identifiers or credentials from another installation.

See [architecture.md](architecture.md) and the README in the selected infrastructure directory for deployment-specific details.
