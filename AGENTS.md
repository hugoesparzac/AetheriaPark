# Project Instructions — AetheriaPark

## Domain & Goal
Internal web management system for a **single amusement park** (no multi-tenancy, no public self-registration) to manage rides, operating schedules, ticket sales, staff accounts, buyers, and operational reports.

### Language Convention
- **English everywhere in code:** All namespaces, classes, methods, DTOs, variables, roles, API routes/endpoints, database tables/columns, `Features/` folders, comments, branch names, and commit messages MUST be written in **English** (e.g., `Features/Sales`, `SaleService`, `/api/sales`, `RideOperator`, `Admin`).
- **UI copy only:** Spanish is permitted strictly for user-facing interface text (labels, buttons, validation messages shown to end users) when the UI is presented in Spanish.

### Roles & Core Business Rules
- **`RideOperator`:** CRUD for rides and operating schedules; registers ticket sales and issues tickets.
- **`Admin`:** CRUD for buyers, employees, and user account assignments.
- **Operating Hours Validation:** Every ride has defined operating schedules (e.g., `17:00–20:00`, `20:00–23:00`). Selling a ticket for a time outside the ride's active schedule (`start_time <= usage_time < end_time`) MUST be rejected authoritatively in the backend (`SaleService`) and flagged in the frontend.
- **Unique Tickets:** Every ticket has a globally unique identification code (enforced with a unique DB index), belongs to a single buyer, and stores the date, time slot, ride reference, and unit price snapshot.
- **Reporting Queries:** Aggregate reports (tickets sold by date/ride, daily/monthly sales totals, operators with assigned rides, top buyer by month/year, top-selling ride) MUST use direct database projections (`Select` into read-only report DTOs with `AsNoTracking()`), never loading full entity graphs into memory.

## Stack & Architecture
- **Monorepo Layout:** `backend/` (.NET 10), `frontend/` (Angular), and `docs/` (domain & database specs) with unified root `.editorconfig`, `.gitattributes`, `.gitignore`, `global.json`, and `compose.yml`.
- **Backend (`backend/AetheriaPark.slnx`):**
  - Runtime & SDK: `.NET 10` (`net10.0`), `Nullable=enable`, `ImplicitUsings=enable` centralized in `backend/Directory.Build.props`.
  - Architecture: 3-layer **N-Tier** (`AetheriaPark.API -> AetheriaPark.Business -> AetheriaPark.Data`) organized **by feature** under `Features/` (`Auth`, `Users`, `Employees`, `Buyers`, `Rides`, `Sales`, `Tickets`, `Reports`).
  - **Strict Layer Boundary:** `AetheriaPark.API` MUST NOT reference `AetheriaPark.Data`. Register persistence in `AetheriaPark.Data/Persistence/DependencyInjection.cs` (`AddDataServices`) and invoke it from `AetheriaPark.Business/Common/DependencyInjection.cs` (`AddBusinessServices`).
  - Persistence & Validation: PostgreSQL 16 (via `compose.yml`), **EF Core Fluent API** (`IEntityTypeConfiguration<T>` per feature; avoid Data Annotations for schema mapping), `snake_case` schema naming, UUIDv7 PKs (`Guid.CreateVersion7()`), `SaveChangesInterceptor` for audit/soft-delete fields (`deleted_at`), `xmin` optimistic concurrency, and **FluentValidation** in `AetheriaPark.Business`.
  - API Docs & Auth: JWT Bearer authentication + native .NET 10 OpenAPI (`Microsoft.OpenApi` v2.x; `Microsoft.OpenApi.Models` does not exist) with **Scalar** (`/scalar/v1`, `/openapi/v1.json`).
  - Testing Framework: Strictly **xUnit** (`[Fact]`, `[Theory]`). Never use MSTest or NUnit.
- **Frontend (`frontend/`):**
  - Angular (Standalone Components, **Signals**, **Reactive Forms**), TypeScript, ESLint (`@angular-eslint`), and Prettier (`frontend/.prettierrc`).
  - Architecture: Simplified **Feature-Based** (`core/`, `shared/`, `features/`: `login`, `rides`, `sales`, `buyers`, `employees`, `users`, `reports`) with role-based route guards (`admin.guard.ts`, `ride-operator.guard.ts`).
  - Testing Framework: Strictly **Vitest**. Never use Jasmine/Karma or Jest.

## Reference Documentation (Source of Truth)
Consult these files in `docs/` before creating or modifying entities, EF Core configurations, migrations, services, or reporting queries:
- `docs/assumptions.md`: Authoritative domain rules, schedule boundary semantics (`start_time <= usage_time < end_time`), auditing, soft-delete cascading, and reporting definitions.
- `docs/uml_class_diagram.md`: Domain entities, `AuditableEntity` base class, `EmployeeRole` enum (`Admin`, `RideOperator`), and cardinalities.
- `docs/relational_model.dbml`: PostgreSQL tables, foreign keys, partial unique indexes (`WHERE deleted_at IS NULL`), and check constraints.
- `docs/data_dictionary.md`: Exact `snake_case` column names, data types, nullability, and index names.
- Keep `docs/` in sync whenever a schema or business-rule decision changes.

## Code Style & Quality Gates (Enforced by CI & Husky)
- **Strict Build Rules:** `backend/Directory.Build.props` enforces `AnalysisLevel=latest-all`, `EnforceCodeStyleInBuild=true`, and `TreatWarningsAsErrors=true`. Zero compiler or Roslyn analyzer warnings are permitted.
- **C# Conventions (`.editorconfig`):**
  - File-scoped namespaces (`namespace AetheriaPark.Business.Features.Sales;`), Allman braces, 4-space indentation, `LF`. Never omit braces on single-line control statements.
  - Explicit types instead of `var` for built-in types and whenever the type is not immediately apparent on the right-hand side (`IDE0008`).
  - Prefer modern C# syntax: collection expressions (`[...]`), pattern matching, and `switch` expressions.
  - Naming: `IPascalCase` interfaces, `PascalCase` types/constants/members, `_camelCase` private/internal fields (`readonly` when never reassigned).
- **Frontend Conventions:** 2-space indentation, `LF`, single quotes in `.ts`, `printWidth: 100` in Prettier.
- **Verification:** Before finishing any task, run the formatting, lint, build, and test checks matching the modified stack(s).

## Testing Strategy (for `/pair`)
- **Business Logic & Validation (`AetheriaPark.UnitTests`):** xUnit `[Fact]` / `[Theory]` testing services and validators in isolation—especially operating-hour boundary checks, overlapping schedules, unique ticket code generation, and role/domain errors.
- **API, Persistence & Reports (`AetheriaPark.IntegrationTests`):** xUnit integration tests verifying HTTP contracts, role authorization (`RideOperator` vs. `Admin`), EF Core constraints (partial unique indexes, unique ticket code, soft deletes), and the 7+ aggregate reporting queries.
- **Frontend Behavior (`frontend/`):** Vitest tests verifying role guards (`admin.guard.ts`, `ride-operator.guard.ts`), reactive form validation (including out-of-hours warnings), Signals state, and component interactions.
- **Manual Verification:** Visual polish, responsive layout, Scalar UI interactive auth flow, and full-stack smoke testing with Docker PostgreSQL.

## Guardrails (Do Not)
- Do **not** introduce Clean Architecture, Modular Monolith, Microservices, MediatR, or Redis—keep 3-layer N-Tier by-feature and use `IMemoryCache` if in-memory caching is ever needed.
- Do **not** create `frontend/.gitignore` or `frontend/.editorconfig`; keep both unified at the repository root.
- Do **not** duplicate `<TargetFramework>`, `<Nullable>`, or `<ImplicitUsings>` in individual `.csproj` files.
- Do **not** run `npm audit fix --force` in `frontend/`.
- Do **not** commit `.env`, `appsettings.Local.json`, `appsettings.Production.json`, keys, or connection strings (enforced by Gitleaks).

## Workflow & Issue Tracking (GitHub CLI)
- Never create `backlog.md` or `plan.md`. All stories and plans live in GitHub Issues via `gh`.
- Work strictly in vertical slices (`Data -> Business -> API -> Angular -> Tests` in one issue).
- Branch naming must match `<type>/<kebab-case-description>` (e.g., `feat/sales-schedule-validation`, `fix/monthly-sales-report`).
- PR titles must also follow Conventional Commits (e.g., `feat(sales): validate ride operating hours`); a plain issue title fails the `Validate PR Title` CI check.
- **Never run `git commit` automatically** and never bypass hooks with `--no-verify`. Propose Conventional Commit messages (`feat`, `fix`, `test`, `refactor`, `perf`, `docs`, `style`, `chore`, `ci`) with a max 72-character title, a blank second line, and `Closes #<issue>` in the body when completing a story.

## Commands (Run from Repository Root)
- **Start local PostgreSQL:** `docker compose up -d`
- **Backend — build & verify format:** `dotnet format backend/AetheriaPark.slnx --verify-no-changes && dotnet build backend/AetheriaPark.slnx --configuration Release`
- **Backend — run all tests:** `dotnet test backend/AetheriaPark.slnx`
- **Backend — unit tests only:** `dotnet test backend/tests/AetheriaPark.UnitTests`
- **Backend — integration tests only:** `dotnet test backend/tests/AetheriaPark.IntegrationTests`
- **Backend — run API:** `dotnet run --project backend/src/AetheriaPark.API`
- **Frontend — verify format, lint & build:** `npm --prefix frontend run format:check && npm --prefix frontend run lint && npm --prefix frontend run build`
- **Frontend — run tests (Vitest):** `npm --prefix frontend test -- --watch=false`
- **Frontend — start dev server:** `npm --prefix frontend start`
- **Auto-format all:** `dotnet format backend/AetheriaPark.slnx && npm --prefix frontend run format && npm --prefix frontend run lint -- --fix`

## Skill Routing (Load automatically when applicable)
- **Process:** `backlog`, `story`, `pair`
- **Backend (.NET / C# / EF Core):** `csharp-expert`, `csharp-refactoring`, `dotnet-webapi`, `optimizing-ef-core-queries`
- **Frontend (Angular / UI):** `angular-developer`, `design-taste-frontend`, `ui-ux-pro-max`
- **Docker:** `docker-compose-patterns`, `docker-project-foundations`, `docker-build-strategies`
- **Testing (xUnit / Vitest):** `code-testing`, `assertion-quality`, `test-anti-patterns`, `test-smell-detection`, `test-gap-analysis`, `coverage-analysis`, `run-tests`

## Project Conventions & Expensive Decisions
<!-- Automatically updated when running /backlog and /pair -->
