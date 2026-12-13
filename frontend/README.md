# AetheriaPark Frontend

Angular portal for the AetheriaPark internal management system. See the [repository README](../README.md) for project scope, architecture, and local setup.

## Development

Run commands from the repository root:

```bash
npm --prefix frontend start                    # dev server at http://localhost:4200
npm --prefix frontend test -- --watch=false
npm --prefix frontend run lint
npm --prefix frontend run build
```

The dev server proxies `/api` to `http://localhost:5299`; start the API and PostgreSQL as described in the root README.

## Structure

- `src/app/core/` — authentication, guards, and interceptors.
- `src/app/features/` — login, portal shell, ride catalog and schedules, sales workspace (tickets, vouchers, history, reschedule/cancel), buyers, employees, users, and ride check-in.
- `src/app/shared/` — reusable form utilities and the shared pagination component.