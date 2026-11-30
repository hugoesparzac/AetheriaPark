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
The system is strictly for internal park staff (no public self-registration; accounts are provisioned by administrators):

- **`RideOperator`:** Manages rides, operating schedules, and ticket sales.
- **`Admin`:** Manages buyers, employees, and user account assignments.

### Business Rules
- **Operating Hours Validation:** Every ride has defined operating schedules (e.g., `17:00–20:00`, `20:00–23:00`). Ticket sales for a time outside the ride's active schedule (`start_time <= usage_time < end_time`) are rejected.
- **Unique Tickets:** Each ticket has a globally unique identification code, belongs to a single buyer, and records the date, time slot, ride, and price snapshot.

### Modules
- **CRUD:** Users, Employees, Buyers, Rides & Schedules, Sales, and Tickets.
- **Reports & Queries:**
  - Total tickets sold across all rides on a specific date.
  - Total tickets sold for a specific ride on a specific date.
  - Total sales revenue for a specific day.
  - Total sales revenue for a specific month and year.
  - List of ride operators with their assigned rides.
  - Top buyer by ticket volume for a specific month and year.
  - Top-selling ride to date.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Backend** | .NET 10 (LTS), ASP.NET Core Web API (Controllers), Entity Framework Core, PostgreSQL, FluentValidation, OpenAPI & Scalar, xUnit |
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
│   ├── data_dictionary.md           # PostgreSQL tables, columns, constraints, and indexes
│   ├── relational_model.dbml        # DBML schema (compatible with dbdiagram.io)
│   └── uml_class_diagram.md         # Mermaid UML domain class diagram
├── frontend/
│   ├── angular.json
│   ├── eslint.config.js
│   ├── package.json
│   └── src/app/
│       ├── core/                    # Auth, Guards, Interceptors, Layout
│       ├── shared/                  # Reusable UI components & pipes
│       └── features/                # login, rides, sales, buyers, employees, users, reports
├── .editorconfig
├── .env.example                     # Environment template for PostgreSQL
├── .gitattributes
├── .gitignore
├── AGENTS.md                        # Repository instructions for AI coding agents
├── compose.yml                      # Local PostgreSQL container
├── CONTRIBUTING.md
├── global.json                      # Pins .NET 10 SDK across the monorepo
├── LICENSE
└── README.md
```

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
git clone [https://github.com/hugoesparzac/AetheriaPark.git](https://github.com/hugoesparzac/AetheriaPark.git)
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

```bash
dotnet restore backend/AetheriaPark.slnx
dotnet build backend/AetheriaPark.slnx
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

### Design & Data Model (`docs/`)

| Document | Description |
| :--- | :--- |
| [System Assumptions](docs/assumptions.md) | Domain scope, role rules, auditing, soft deletes, concurrency, and reporting semantics. |
| [UML Class Diagram](docs/uml_class_diagram.md) | Mermaid class diagram of domain entities, `AuditableEntity`, and cardinalities. |
| [Relational Model (DBML)](docs/relational_model.dbml) | PostgreSQL schema definition ready to render on [dbdiagram.io](https://dbdiagram.io/). |
| [Data Dictionary](docs/data_dictionary.md) | Detailed breakdown of tables, columns, check constraints, and indexes. |

### Interactive API Reference
In development mode, the backend exposes the OpenAPI specification and interactive **Scalar** UI:

- **Scalar UI:** `http://localhost:<port>/scalar/v1`
- **OpenAPI Spec:** `http://localhost:<port>/openapi/v1.json`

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
