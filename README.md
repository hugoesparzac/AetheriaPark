<h1 align="center">AetheriaPark</h1>

<div align="center">

[![Backend CI](https://img.shields.io/github/actions/workflow/status/hugoesparzac/AetheriaPark/backend-ci.yml?branch=main&style=for-the-badge&label=Backend%20CI)](https://github.com/hugoesparzac/AetheriaPark/actions/workflows/backend-ci.yml)
[![Frontend CI](https://img.shields.io/github/actions/workflow/status/hugoesparzac/AetheriaPark/frontend-ci.yml?branch=main&style=for-the-badge&label=Frontend%20CI)](https://github.com/hugoesparzac/AetheriaPark/actions/workflows/frontend-ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg?style=for-the-badge)](LICENSE)
[![PRs Welcome](https://img.shields.io/badge/PRs-welcome-brightgreen.svg?style=for-the-badge)](CONTRIBUTING.md)

![.NET 10](https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge)
![Angular](https://img.shields.io/badge/Angular-DD0031?style=for-the-badge&logo=angular&logoColor=white)
![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?style=for-the-badge&logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white)

</div>

---

<p align="center">
Internal management system for an amusement park to administer rides, operating schedules, ticket sales, staff accounts, and operational reports. Built as a monorepo with <strong>.NET 10</strong> and <strong>Angular</strong>.
</p>

---

## Core Features

### Roles & Access Control
The system is strictly for internal park staff (no public self-registration; accounts are created and managed by administrators):

- **`Admin`:** Manages the ride catalog, employees (including many-to-many ride assignments for operators), employee login accounts (create, edit, activate/deactivate, remove), buyers, and all operational/financial reports.
- **`RideOperator`:** Edits their assigned rides, configures operating schedules with fixed-duration slots and capacities, searches/registers buyers, sells/reschedules/cancels tickets, issues printable QR vouchers, and validates visitor check-in on assigned rides.

### Business Rules
- **Ride Catalog Integrity:** Admins manage a soft-deletable catalog where active ride names are trimmed and unique ignoring case, ticket prices are strictly positive, and every mutation records the acting user.
- **Staff & Assignment Integrity:** Admin-managed employees store trimmed fields, lowercase emails, and case-insensitive unique active document/email identifiers. Admin employees cannot hold ride assignments; self-demotion and self-removal are blocked; removing an employee revokes their login and clears assignments; removing a ride clears operator assignments and soft-deletes its schedules.
- **Login Account & Session Integrity:** Admin-managed accounts enforce one active account per employee, trimmed case-insensitive unique usernames, fixed employee linkage, and an 8–128 character password policy with uppercase, lowercase, digit, and special-character requirements. Deactivation or removal blocks sign-in and invalidates existing sessions on the next authenticated request; employee role changes apply immediately to existing sessions; removal frees the username and employee without deleting the employee. Admins cannot deactivate or remove their own account.
- **Schedules, Slots & Capacity Validation:** Every ride has non-overlapping operating schedules with fixed-duration time slots and per-slot capacity limits. Each window must fit whole slots, so its duration is an exact multiple of the slot duration. Ticket sales and reschedules are restricted to a maximum **7-day advance window** on active slots (`start_time <= usage_time < end_time`) with available capacity.
- **Rescheduling, Cancellation & Check-In:** Unused tickets can be rescheduled **at most once** or canceled (individually or as a full sale) only when **more than 24 hours** remain before the scheduled slot. Actions require a current ride assignment for every affected ticket; rescheduling requires an active ride, cancellation remains allowed on deactivated rides, and full-sale cancellation is atomic. Checking in a ticket (via code or browser QR scan) marks it as used and locks it against reuse, rescheduling, or cancellation.
- **Unique Tickets & QR Vouchers:** Each ticket has a globally unique identification code, belongs to a single buyer, records the date, time slot, ride, and price snapshot, and provides a printable/downloadable QR voucher.

### Modules
- **Operations:** Users & Login Accounts, Employees & Ride Assignments, Buyers, Rides & Slot Schedules, Ticket Sales, QR Vouchers, Rescheduling/Cancellations, and Ride Check-In.
- **Reports & Queries (`Admin` only):**
  - Total non-canceled tickets sold across all rides on a specific purchase date.
  - Total non-canceled tickets sold for a specific ride on a specific purchase date.
  - Total net sales revenue for a specific day.
  - Total net sales revenue for a specific month and year.
  - List of active ride operators with all their assigned rides.
  - Top buyer by ticket volume for a specific month and year.
  - Top-selling ride to date.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Backend** | .NET 10 (LTS), ASP.NET Core Web API (Controllers), Entity Framework Core, PostgreSQL, FluentValidation, OpenAPI & Scalar, Serilog, xUnit |
| **Frontend** | Angular, TypeScript, Signals, Reactive Forms, Vitest, ESLint, Prettier |
| **DevOps & Quality** | Docker Compose, Husky.Net, EditorConfig, GitHub Actions (path-filtered CI, PR checks, Gitleaks), Dependabot |

---

## Architecture & Repository Structure

- **Backend (`backend/`):** 3-layer **N-Tier** (`API → Business → Data`) organized **by feature** (`Features/`).
- **Frontend (`frontend/`):** Simplified **Feature-Based** structure (`core/`, `shared/`, `features/`) with role-based route guards.

```text
AetheriaPark/
├── .github/
│   ├── workflows/
│   │   ├── backend-ci.yml
│   │   ├── frontend-ci.yml
│   │   ├── pr-title-check.yml
│   │   └── secret-scan.yml
│   ├── dependabot.yml
│   └── pull_request_template.md
├── .husky/                          # Git hooks (pre-commit, commit-msg, pre-push)
├── backend/
│   ├── Directory.Build.props
│   ├── global.json                  # Pins the .NET 10 SDK when running from backend/
│   ├── AetheriaPark.slnx
│   ├── src/
│   │   ├── AetheriaPark.API/        # Controllers (by Feature), Middlewares, OpenAPI, Program.cs
│   │   ├── AetheriaPark.Business/   # Services, DTOs, Validators (by Feature)
│   │   └── AetheriaPark.Data/       # Entities, EF Core Fluent API, DbContext, Migrations
│   └── tests/
│       ├── AetheriaPark.UnitTests/
│       └── AetheriaPark.IntegrationTests/
├── docs/
│   ├── assumptions.md               # Domain, security, auditing, and reporting assumptions
│   ├── api_conventions.md           # Error, pagination, logging, rate-limit, and mapping conventions
│   ├── data_dictionary.md           # PostgreSQL tables, columns, constraints, and indexes
│   ├── relational_model.dbml        # DBML schema (compatible with dbdiagram.io)
│   └── uml_class_diagram.md         # Mermaid UML domain class diagram
├── frontend/
│   ├── angular.json
│   ├── eslint.config.js
│   ├── package.json
│   └── src/app/
│       ├── core/                    # Auth, Guards, Interceptors
│       ├── shared/                  # Reusable UI components & pipes
│       └── features/                # login, portal, rides, sales, buyers, employees, users, check-in
├── .editorconfig
├── .env.example                     # Environment template for PostgreSQL
├── .gitattributes
├── .gitignore
├── AGENTS.md                        # Repository instructions for AI coding agents
├── compose.yaml                     # Local PostgreSQL container
├── CONTRIBUTING.md
├── LICENSE
└── README.md
```

---

## API & Cross-Cutting Conventions

- **Errors:** domain exceptions are mapped centrally to `ProblemDetails` by `DomainExceptionHandler`; controllers do not catch them. Unknown failures return a generic `500` without stack traces.
- **Pagination:** paged endpoints (`buyers`, `employees`, `rides`, `users`, and `sales` history) return `{ items, page, pageSize, totalCount, totalPages }` with `pageSize` limited to `10`, `30`, or `100`; directories and sales history accept a trimmed `search` query. Unpaged `options` endpoints feed selection controls.
- **Logging:** Serilog writes to the console and daily rolling files under `backend/src/AetheriaPark.API/logs/`, enriched request events include the authenticated user, and tests log to the console only.
- **Rate limiting:** only `/api/auth/login` is limited (5 requests per minute per client IP) with `429` + `Retry-After` responses.

See [API & Cross-Cutting Conventions](docs/api_conventions.md) for the full contracts.

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 22+](https://nodejs.org/) & npm
- [Angular CLI](https://angular.dev/tools/cli)
- [Docker & Docker Compose](https://docs.docker.com/compose/) (for local PostgreSQL)

---

## Getting Started

### 1. Clone and install Git hooks

```bash
git clone https://github.com/hugoesparzac/AetheriaPark.git
cd AetheriaPark

# Restore local .NET tools (Husky.Net) and attach Git hooks
dotnet tool restore
dotnet husky install
```

### 2. Start PostgreSQL (Docker Compose)

```bash
cp .env.example .env
docker compose up -d
```

### 3. Backend (.NET 10)

Configure local secrets outside the repository (required before the first run):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=aetheria_park;Username=aetheria_user;Password=change_me_local_password" --project backend/src/AetheriaPark.API
dotnet user-secrets set "Jwt:Issuer" "AetheriaPark" --project backend/src/AetheriaPark.API
dotnet user-secrets set "Jwt:Audience" "AetheriaParkPortal" --project backend/src/AetheriaPark.API
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -hex 48)" --project backend/src/AetheriaPark.API
dotnet user-secrets set "BootstrapAdmin:FirstName" "Ada" --project backend/src/AetheriaPark.API
dotnet user-secrets set "BootstrapAdmin:LastName" "Lovelace" --project backend/src/AetheriaPark.API
dotnet user-secrets set "BootstrapAdmin:DocumentNumber" "ADMIN-001" --project backend/src/AetheriaPark.API
dotnet user-secrets set "BootstrapAdmin:Email" "admin@aetheria.park" --project backend/src/AetheriaPark.API
dotnet user-secrets set "BootstrapAdmin:Username" "admin" --project backend/src/AetheriaPark.API
dotnet user-secrets set "BootstrapAdmin:Password" "change_me_admin_password" --project backend/src/AetheriaPark.API
```

Use the same PostgreSQL values as `.env`. Never commit real secrets. On startup the API applies EF Core migrations and idempotently seeds the bootstrap Admin account.
If the API sits behind a reverse proxy, configure `ForwardedHeaders:KnownProxies` or `ForwardedHeaders:KnownIPNetworks` so rate limiting and audit see the real client IP.

Structured logging uses Serilog: console output plus daily rolling files under `backend/src/AetheriaPark.API/logs/` (14 files retained). The `Testing` environment logs to the console only.

```bash
dotnet restore backend/AetheriaPark.slnx
dotnet build backend/AetheriaPark.slnx
# Includes the OpenAPI contract guardrail
dotnet test backend/AetheriaPark.slnx

# Run the API
dotnet run --project backend/src/AetheriaPark.API
```

### 4. Frontend (Angular)

```bash
cd frontend
npm ci

# Start dev server
npm start

# Run unit tests (Vitest)
npm test -- --watch=false
```

---

## Documentation

### Project Documentation (`docs/`)

| Document | Description |
| :--- | :--- |
| [System Assumptions](docs/assumptions.md) | Domain scope, role rules, auditing, soft deletes, concurrency, and reporting semantics. |
| [API & Cross-Cutting Conventions](docs/api_conventions.md) | Error mapping, paginated envelopes, Serilog logging, rate limiting, DTO mapping, and OpenAPI/Scalar conventions. |
| [UML Class Diagram](docs/uml_class_diagram.md) | Mermaid class diagram of domain entities, `AuditableEntity`, and cardinalities. |
| [Relational Model (DBML)](docs/relational_model.dbml) | PostgreSQL schema definition ready to render on [dbdiagram.io](https://dbdiagram.io/). |
| [Data Dictionary](docs/data_dictionary.md) | Detailed breakdown of tables, columns, check constraints, and indexes. |

### Interactive API Reference

In **Development**, the backend exposes the OpenAPI 3.1 document and the interactive **Scalar** UI:

- **Scalar UI:** `http://localhost:5299/scalar/v1` (HTTP launch profile; the HTTPS profile uses `https://localhost:7200`)
- **OpenAPI document:** `http://localhost:5299/openapi/v1.json`

Scalar is configured with the `AetheriaPark API` title, Bearer authentication preselected, C# `HttpClient` code samples, and persistent authentication across reloads. Tags are ordered with `Auth` first, and every operation includes a summary, role requirements, and business-rule notes where applicable.

To authenticate:

1. Open the `Auth` tag and call `POST /api/auth/login` with the bootstrap Admin account.
2. Copy the `token` from the response.
3. Paste it into the **Authentication → Bearer Token** field.
4. Run any authorized operation; the token persists across page reloads.

The login endpoint is limited to 5 requests per minute per client IP and returns `429` with `Retry-After`. See [API & Cross-Cutting Conventions](docs/api_conventions.md) for the error contract, pagination, roles, and business rules.

The OpenAPI JSON is also exposed in the `Testing` environment for the integration contract guardrail; the Scalar UI remains Development-only. Production does not expose either endpoint.

---

## Code Quality & Formatting

Run formatting and verification commands directly from the repository root:

```bash
# Format Backend (.NET)
dotnet format backend/AetheriaPark.slnx

# Format & lint Frontend (Prettier + ESLint)
npm --prefix frontend run format
npm --prefix frontend run lint -- --fix

# Verify without modifying files (matches CI)
dotnet format backend/AetheriaPark.slnx --verify-no-changes
npm --prefix frontend run format:check
npm --prefix frontend run lint
```

---

## Contributing

Please read [CONTRIBUTING.md](CONTRIBUTING.md) for branch naming rules, commit message conventions, and code style guidelines before submitting a pull request.

## License

This project is licensed under the MIT License — see the [LICENSE](LICENSE) file for details.
