# Frontend

The frontend is a React 18 single-page application built with Vite and TypeScript. React Query manages server state; Zustand holds the current authentication state.

## Structure

- `src/App.tsx` defines public, authenticated, administrative, and business routes.
- `src/auth/` contains sign-in and authenticator enrollment flows.
- `src/admin/` contains platform administration tools.
- `src/apps/` contains business workspaces and their pages.
- `src/core/api/` contains shared HTTP clients, authentication refresh, and offline support.
- `src/core/hooks/` contains shared application hooks.

## API access

Keep API calls in the shared client and React Query modules. Do not add ad hoc `fetch` or Axios calls to page components. Mutations should invalidate the affected query keys. Authorization remains a server responsibility; hiding a page or button does not protect an API route.

## Offline behavior

The offline layer caches selected reads and queues explicitly supported writes for later synchronization. Only operations listed by the offline policy can be replayed. Keep replay idempotent, report permanent failures to the user, and avoid storing sensitive data beyond the minimum needed for offline use.

## Development

From this directory, install dependencies with `npm ci`, run `npm test`, and build with `npm run build`. See [testing.md](testing.md) for the scope of each check.
