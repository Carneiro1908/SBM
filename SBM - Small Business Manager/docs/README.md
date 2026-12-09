# Documentation

This guide covers the SBM application and its service boundaries. Start with the topic closest to your task.

## Getting started

- [Local setup](setup.md) — prerequisites, configuration, and local containers.
- [Environment configuration](configuration.md) — variables consumed by Docker Compose and services.
- [Codebase map](codebase.md) — service layout and request flows.
- [Testing and validation](testing.md) — available checks and their limits.

## Architecture and services

- [System architecture](architecture.md) — service boundaries, databases, and deployment model.
- [Backend services](backend.md) — API startup, persistence, and tenant authorization.
- [Frontend](frontend.md) — routing, API access, offline support, and application modules.
- [Supporting services](services.md) — cash report reader, notifications, and auxiliary components.
- [Cash close reader](../services/cash-close-reader/README.md) — input formats, endpoints, and extraction limits.
- [Fiscal engine](../services/fiscal-engine/README.md) — archived fiscal code and its current status.

## Product and API guides

- [API reference](api_reference.md) — routes, request behavior, and authorization.
- [Domain models](domain_models.md) — business and identity entities.
- [Bakery and pastry module](bakery_module.md) — bakery workflows.
- [Restaurant module](restaurant_module.md) — floor plans and reservations.
- [Billing](account_billing.md) and [account tiers](account_tiers.md).
- [Notifications](ntfy_notifications.md) — ntfy configuration.
- [API test coverage](api_test_coverage.md) — endpoint coverage and known gaps.

## Infrastructure

Deployment files are examples. Operators must provide their own cloud project, service accounts, secret values, domains, and state storage. Never reuse resource identifiers or credentials from another deployment.
