# Cash close reader

The cash close reader is an isolated Python API that extracts structured data from point-of-sale cash reports. It does not connect to either application database. The frontend or an API client can review the extracted values before saving them through the business API.

## Requirements

- Python 3.12
- Google Cloud authentication with permission to call Vertex AI when using the hosted model
- A configured Google Cloud project and region supplied through environment variables

## Run locally

Install the service dependencies and set the required environment variables in a local, ignored environment file. Do not commit credentials or real reports.

```bash
python -m venv .venv
python -m pip install -r requirements.txt
uvicorn main:app --host 127.0.0.1 --port 8081
```

## API

- `GET /health` reports whether the process is responding.
- `POST /v1/close-reports/parse` extracts transactions and totals from a cash close report.
- `POST /v1/business-setup/parse` extracts draft business configuration from supported documents.

The supported formats and request schemas are documented in the service source and API OpenAPI output. Model output is an untrusted draft: validate amounts, dates, and business identifiers before persisting it.

## Privacy

Reports may contain sensitive transaction or customer information. Use synthetic files for development, keep uploads out of logs, and retain only the minimum data required for the requested extraction.
