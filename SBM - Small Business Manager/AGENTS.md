# Application guidance

- Read `docs/codebase.md` to locate the relevant modules and request flows.
- Read `docs/testing.md` before choosing validation commands. Run only the checks relevant to the requested change.
- Authentication and business data use separate PostgreSQL databases and APIs. Synchronize across them through explicit HTTP contracts.
- Filter all business data by the authenticated tenant identifier.
- Use the shared API client and React Query hooks in the frontend. Invalidate affected queries after mutations.
- For a schema change, update the entity, `DbContext`, initialization SQL, and idempotent startup migration for the owning API.
- Keep code comments short, factual, and in English. Remove comments that only restate the code.
- Never include secrets, real account details, customer data, machine-specific paths, or production resource identifiers in source files or documentation.
