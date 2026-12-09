# Repository guidance

- Application code and technical documentation are written in English. User-facing translations may use the language supported by the product.
- Keep authentication data and business data in their separate services and databases. Do not add cross-database queries.
- Scope every business API operation to the authenticated tenant.
- The frontend uses React Query. Keep API access in the existing query modules and invalidate related query keys after mutations.
- Never commit credentials, local environment files, private customer data, logs, build outputs, or IDE state.
- Use placeholder values in examples and keep deployment configuration specific to each operator outside the source tree.
- Update the relevant documentation when changing API contracts, data models, or application workflows.
- Check the working tree before and after a task and preserve unrelated local changes.
