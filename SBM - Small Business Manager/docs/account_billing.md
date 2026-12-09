# Billing operations

Billing records are maintained by the Auth API. The administrative interface displays and updates billing status; it does not collect or process card details.

## Data boundary

- Account and billing metadata belongs to the Auth database.
- Business transactions belong to the owning business service and database.
- Never join billing data to business data with a cross-database query. Use explicit API contracts when a workflow needs both.

## Operational guidance

Keep payment provider credentials in the deployment secret manager. Record only the minimum provider reference and status required to reconcile an account. Do not store card numbers, security codes, or payment credentials in the application database or logs.
