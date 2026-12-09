# Bakery and pastry workflows

Bakery and pastry workspaces share the BPR API and product model. The frontend module is under `frontend/src/apps/bakery/`.

## Main workflows

- **Overview:** dashboard metrics and recent activity.
- **Catalogue:** products, categories, prices, and recipe or bill-of-material details.
- **Orders:** customer orders and their item-level status.
- **Customers:** customer records and account history.
- **Inventory:** stock items, movements, and waste records.
- **Purchasing:** suppliers, purchase orders, and stock receipts.
- **Custom orders:** tailored pastry orders with customer requirements and due dates.
- **Appointments:** service availability and scheduled appointments.
- **Production:** production planning and related stock use.
- **Finance:** income and expense records for the selected business.

## Implementation rules

Business data is always scoped to the current tenant. Use the query hooks in `frontend/src/apps/bakery/api/bakeryQueries.ts`, invalidate affected keys after mutations, and keep domain rules in the BPR API services. Validate that related products, customers, staff, and orders belong to the same business before saving a relationship.

The cash close reader can suggest transaction data from a report. Treat its output as a draft and require review before saving financial records.
