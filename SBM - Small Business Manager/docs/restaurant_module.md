# Restaurant module

Restaurant support is split between shared BPR workflows and a dedicated restaurant service. The shared workspace provides product, order, staff, and financial operations. The restaurant API owns floor layouts, tables, and reservations.

## Service boundaries

The restaurant service has its own PostgreSQL database and API. Do not add direct queries between it, the Auth database, and the BPR database. Use HTTP contracts for workflows that need data from another service.

## Floor and reservation workflows

The frontend floor view is in `frontend/src/apps/restaurant/RestaurantFloor.tsx`; query hooks are in `frontend/src/apps/restaurant/api/restaurantQueries.ts`. The API validates table and reservation identifiers and checks that related records belong to the same restaurant.

## Status and limitations

This module is under active development. Review the current endpoints and tests before relying on behavior not covered by the application. Do not treat a successful HTTP response as proof that an external payment or reservation provider completed an operation.
