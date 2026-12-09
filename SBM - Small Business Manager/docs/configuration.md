# Environment configuration

Compose reads configuration from the process environment or a local `.env` file. Keep local and production settings separate. The names below are configuration keys, not values; the repository contains no production values.

## Local application

| Variable | Purpose |
| --- | --- |
| `AUTH_DB_USER`, `AUTH_DB_PASSWORD` | Credentials for the Auth database. |
| `BAKERY_DB_USER`, `BAKERY_DB_PASSWORD` | Credentials for the BPR database. |
| `RESTAURANT_DB_USER`, `RESTAURANT_DB_PASSWORD` | Credentials for the restaurant database. |
| `GROCERY_DB_USER`, `GROCERY_DB_PASSWORD` | Credentials for an isolated grocery deployment. |
| `JWT_SECRET` | Random signing key shared by services that validate access tokens. Use at least 64 bytes of random material where required by the service. |
| `SBM_ADMIN_EMAIL`, `SBM_ADMIN_FULL_NAME`, `SBM_ADMIN_PASSWORD` | Optional local bootstrap administrator. Use a unique local password. |
| `SBM_TEST_EMAIL`, `SBM_TEST_FULL_NAME`, `SBM_TEST_PASSWORD` | Optional local test account. Use synthetic account details. |
| `SBM_ADMIN_USER_ID`, `SBM_TEST_USER_ID`, `SBM_TEST_BUSINESS_ID` | Stable local bootstrap identifiers. |
| `PUBLIC_DOMAIN`, `PUBLIC_ORIGIN` | Browser-facing hostname and origin for cookie and CORS configuration. |
| `GOOGLE_CLOUD_PROJECT`, `GOOGLE_CLOUD_LOCATION`, `VERTEX_MODEL_ID` | Optional Vertex AI project, region, and model settings for the cash close reader. |
| `MARKETING_ACCESS_EMAIL`, `MARKETING_ACCESS_TOKEN` | Optional shared demo login. Anyone who obtains the token can start a session as the configured active, non-admin account. Do not use a privileged account; revoke or rotate the token if the link is exposed. |

## Deployment configuration

The GCP deployment Compose file also uses `IMAGE_REGISTRY`, `IMAGE_NAMESPACE`, `IMAGE_TAG`, and `BOOTSTRAP_SYNC_PASSWORDS`. GitHub Actions reads database credentials, JWT signing material, bootstrap account values, and cloud authentication from repository or environment secrets. Configure `GCP_PROJECT_ID`, `GCP_REGION`, `GCP_ZONE`, `GCP_ARTIFACT_REPOSITORY`, `GCP_APP_INSTANCE`, `GCP_INSTANCE_USER`, and `TERRAFORM_STATE_BUCKET` as repository variables before enabling the workflows. The application deployment is manual and does not run on pushes.

## Secret handling

- Use a secret manager or CI secret store for credentials. Do not commit `.env` files or paste secrets into issues or logs.
- Use unique values for each installation and environment.
- Restrict cloud service accounts to the permissions required by the workflow.
- If a secret appears in Git history, revoke it first, then rewrite the affected history before making the repository public. Deleting the latest copy does not invalidate a credential.
