# Project Instructions — AetheriaPark

## Domain & Goal
Internal web management system for a **single amusement park** (no multi-tenancy, no public self-registration) to manage rides, operating schedules, ticket sales, staff accounts, buyers, and operational reports.

### Language Convention
- **English everywhere in code:** All namespaces, classes, methods, DTOs, variables, roles, API routes/endpoints, database tables/columns, `Features/` folders, comments, branch names, and commit messages MUST be written in **English** (e.g., `Features/Sales`, `SaleService`, `/api/sales`, `RideOperator`, `Admin`).
- **UI copy only:** Spanish is permitted strictly for user-facing interface text (labels, buttons, validation messages shown to end users) when the UI is presented in Spanish.

### Roles & Core Business Rules
- **`Admin`:** Full CRUD for the ride catalog (`Rides`), `Employees` (including **many-to-many** ride assignments for `RideOperator` staff), employee login accounts (`Users`: create, edit, activate/deactivate, remove), and the `Buyers` directory; exclusive access to all **7 operational and financial reports**.
- **`RideOperator`:** Views/edits **only their assigned rides** and configures their operating schedules, fixed-duration time slots, and per-slot capacities; selects existing `Buyers` or quick-registers new ones only inside the ticket-sale flow, with no standalone buyers directory or edit/delete access; sells tickets for their assigned active rides, reviews only their own or assigned-ride sale history, prints/downloads QR ticket vouchers, reschedules or cancels tickets/sales under the 24h rule, and validates visitor check-in on assigned rides.
- **Ride Catalog Integrity:** Active ride names are stored trimmed and unique ignoring case (partial unique index on `LOWER(name)`); ticket prices are strictly positive `NUMERIC(10,2)`; catalog removals are soft deletes and all mutations are attributed to the acting user.
- **Staff Management Integrity:** Admin-managed employees store trimmed text, normalize `email` to lowercase, and enforce active `document_number`/`email` uniqueness ignoring case; `Admin` employees cannot hold ride assignments. Admins cannot remove their own employee record or demote their own `Admin` role, and employee removals soft-delete active `employee_rides` rows plus the linked `User` account. Ride removals clear active operator assignments and soft-delete active schedules.
- **Login Account & Session Integrity:** Login accounts are Admin-managed and limited to one active account per employee. Usernames are stored trimmed and unique ignoring case among non-deleted accounts (deactivated accounts keep their username; removal frees it), employee linkage is fixed after creation, and passwords enforce 8–128 characters with uppercase, lowercase, digit, and special-character requirements (a blank password on edit keeps the current hash). Deactivation/removal blocks new sign-ins, invalidates existing sessions on the next authenticated request, and removal frees the employee for a new account without deleting the employee. Admins cannot deactivate or remove their own account. Every authenticated request revalidates the account and linked employee and projects the employee's current name/role, so role changes apply immediately.
- **Schedules, Fixed-Duration Slots & Capacity:** Every ride defines non-overlapping operating schedules (daily or by day of week) with a fixed `slot_duration_minutes` and `slot_capacity`; each window must fit whole slots, so its duration is an exact multiple of the slot duration. Selling or rescheduling a ticket outside a valid active slot (`start_time <= usage_time < end_time`, aligned to slot duration), beyond the **7-day maximum advance window**, or when the slot capacity is full MUST be rejected authoritatively in the backend and flagged in the frontend.
- **Rescheduling, Cancellation & Check-In Rules:**
  - Tickets can be purchased or rescheduled at most **7 calendar days** ahead of the current park date/time.
  - An unused, non-canceled ticket may be rescheduled **at most once** (`reschedule_count <= 1`) only when **more than 24 hours** remain before its currently scheduled date/time.
  - Individual tickets or an entire sale may be canceled (soft-deleted) only when **more than 24 hours** remain before the scheduled date/time of the affected ticket(s) and none have been checked in; canceling an individual ticket recalculates `sales.total_amount` (and soft-deletes the parent `Sale` if no active tickets remain).
  - Rescheduling and cancellation require a current assignment to every affected ticket's ride, even for the operator who registered the sale; rescheduling also requires an active ride, while cancellation remains allowed after a ride is deactivated. Full-sale cancellation is atomic: if any active ticket is ineligible, no sale or ticket data is modified.
  - Visitor check-in (via `ticket_code` lookup or browser QR scan on an operator's assigned ride) is valid only on the current park date, inside the ticket's scheduled fixed-duration slot, and under an active matching schedule; success marks the ticket as used (`checked_in_at`), permanently preventing reuse, rescheduling, or cancellation, and concurrent duplicate check-ins surface one success and one conflict.
- **Unique Tickets & QR Vouchers:** Every ticket has a globally unique identification code (enforced with a unique DB index), belongs to a single buyer via its parent `Sale`, stores the date, time slot, ride reference, and unit price snapshot, and renders a printable/downloadable voucher with its code and QR.
- **Reporting Queries (`Admin` only):** Aggregate reports (non-canceled tickets sold by **purchase date** across all rides or by ride, daily/monthly net sales revenue, active operators with all their assigned rides, top buyer by month/year, top-selling ride to date) MUST use direct database projections (`Select` into read-only report DTOs with `AsNoTracking()`), never loading full entity graphs into memory.

## Stack & Architecture
- **Monorepo Layout:** `backend/` (.NET 10), `frontend/` (Angular), and `docs/` (domain & database specs) with unified root `.editorconfig`, `.gitattributes`, `.gitignore`, and `compose.yaml`, plus a backend-scoped `global.json`.
- **Backend (`backend/AetheriaPark.slnx`):**
  - Runtime & SDK: `.NET 10` (`net10.0`) pinned by `backend/global.json` (run backend commands from `backend/` to honor the pin; CI uses `working-directory: backend`), `Nullable=enable`, `ImplicitUsings=enable` centralized in `backend/Directory.Build.props`.
  - Architecture: 3-layer **N-Tier** (`AetheriaPark.API -> AetheriaPark.Business -> AetheriaPark.Data`) organized **by feature** under `Features/` (`Auth`, `Users`, `Employees`, `Buyers`, `Rides`, `Sales`, `Tickets`; `Reports` arrives in M3).
  - **Strict Layer Boundary:** `AetheriaPark.API` MUST NOT reference `AetheriaPark.Data`. Register persistence in `AetheriaPark.Data/Persistence/DependencyInjection.cs` (`AddDataServices`) and invoke it from `AetheriaPark.Business/Common/DependencyInjection.cs` (`AddBusinessServices`).
  - **Response DTOs:** API controllers return Business-layer DTOs; never expose `AetheriaPark.Data` entities from endpoints.
  - **API Error Contract:** Domain exceptions are mapped centrally by `AetheriaPark.API/Common/DomainExceptionHandler.cs` (`IExceptionHandler` + `ProblemDetails`); controllers inherit `AetheriaParkControllerBase` and MUST NOT catch or map domain exceptions themselves. Add every new domain exception to the handler and cover its status in integration tests. Unknown exceptions fall back to a generic `500` without stack traces.
  - **Pagination Contract:** Paged endpoints (`buyers`, `employees`, `rides`, `users`, and `sales` history) return `PagedResult<T>` (`items`, `page`, `pageSize`, `totalCount`, `totalPages`); `pageSize` accepts only `10`, `30`, or `100`. Directories and sales history accept a trimmed `search` query. Repositories expose `CountAsync` + `GetPageAsync` with deterministic ordering and an `Id` tiebreaker; count and page queries run sequentially. Selection controls use the unpaged `GET /api/rides/options` and `GET /api/users/available-employees` endpoints. Angular directories use the shared `shared/pagination` component.
  - **Logging:** Serilog.AspNetCore with console + daily rolling file sinks (`logs/`, 14 files); `UseSerilogRequestLogging` enriches `UserId`/`Role`; `Testing` uses console only. Never log passwords or tokens.
  - **Rate Limiting:** Only `/api/auth/login` is limited (5/minute per client IP, fixed window, no queue). Rejections return `429 problem+json` with `Retry-After` from limiter metadata. A global limiter is intentionally omitted.
  - Persistence & Validation: PostgreSQL 16 (via `compose.yaml`), **EF Core Fluent API** (`IEntityTypeConfiguration<T>` per feature; avoid Data Annotations for schema mapping), `snake_case` schema naming, UUIDv7 PKs (`Guid.CreateVersion7()`), `SaveChangesInterceptor` for audit/soft-delete fields (`created_at`, `updated_at`, `created_by`/`updated_by` from the JWT `userId` claim, `deleted_at`), `xmin` optimistic concurrency, and **FluentValidation** in `AetheriaPark.Business`.
  - API Docs & Auth: JWT Bearer authentication + native .NET 10 OpenAPI (`Microsoft.OpenApi` v2.x; `Microsoft.OpenApi.Models` does not exist) with **Scalar** (`/scalar/v1`, `/openapi/v1.json`). Both are Development-only; `Testing` exposes only the OpenAPI JSON for contract tests.
  - **OpenAPI & Scalar Maintenance:** Document every controller action with an English XML `<summary>` and add `<remarks>` where business rules apply; the API loads `AetheriaPark.API.xml` at runtime to populate Scalar. Keep stable `operationId`s (`{Controller}_{Action}`), canonical content types (`application/json` success, `application/problem+json` errors), role metadata (`x-roles` + description), ordered/described tags with `Auth` first, and `OpenApiDocumentTests` green.
  - Testing Framework: Strictly **xUnit** (`[Fact]`, `[Theory]`). Never use MSTest or NUnit.
- **Frontend (`frontend/`):**
  - Angular (Standalone Components, **Signals**, **Reactive Forms**), TypeScript, ESLint (`@angular-eslint`), and Prettier (`frontend/.prettierrc`).
  - Architecture: Simplified **Feature-Based** (`core/`, `shared/`, `features/`: `login`, `portal`, `rides`, `sales`, `buyers`, `employees`, `users`, `check-in`; `reports` arrives in M3) with role-based route guards (`admin.guard.ts`, `ride-operator.guard.ts`).
  - Portal shell: desktop sidebar navigation plus sign-out button; at `≤760px` a topbar hamburger hosts role navigation and sign-out.
  - Testing Framework: Strictly **Vitest**. Never use Jasmine/Karma or Jest.

## Reference Documentation (Source of Truth)
Consult these files in `docs/` before creating or modifying entities, EF Core configurations, migrations, services, controllers, or reporting queries:
- `docs/assumptions.md`: Authoritative domain rules, schedule boundary semantics (`start_time <= usage_time < end_time`), auditing, soft-delete cascading, and reporting definitions.
- `docs/api_conventions.md`: Error mapping, pagination envelopes, Serilog logging, rate limiting, and DTO mapping rules.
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
- **API, Persistence & Reports (`AetheriaPark.IntegrationTests`):** xUnit integration tests verifying HTTP contracts, paged envelopes and invalid page parameters, centralized exception mapping, role authorization (`RideOperator` vs. `Admin`), immediate session revocation and live role updates on existing tokens, EF Core constraints (partial unique indexes including case-insensitive ride names via `LOWER(name)`, usernames via `LOWER(username)`, and buyer documents via `LOWER(document_number)`, unique ticket code, soft deletes), audit attribution, ticket check-in date/slot rules and concurrent duplicate check-ins, and the 7+ aggregate reporting queries.
- **OpenAPI Contract (`AetheriaPark.IntegrationTests`):** `OpenApiDocumentTests` validates security, required bodies, canonical content types, `401`/`403`/`429`, tags, summaries, operationIds, examples, and the Sales `400` schema; it runs in the standard backend CI test step.
- **Frontend Behavior (`frontend/`):** Vitest tests verifying role guards (`admin.guard.ts`, `ride-operator.guard.ts`), reactive form validation (including out-of-hours warnings), Signals state, catalog CRUD interactions, responsive portal navigation, sales workspace actions, check-in workspace behavior, and component interactions.
- **Manual Verification:** Visual polish and responsive layout (desktop/mobile in a real browser), Scalar UI interactive auth flow with persistent Bearer token and C# `HttpClient` samples, and full-stack smoke testing with Docker PostgreSQL.

## Guardrails (Do Not)
- Do **not** introduce Clean Architecture, Modular Monolith, Microservices, MediatR, or Redis—keep 3-layer N-Tier by-feature and use `IMemoryCache` if in-memory caching is ever needed.
- Do **not** create `frontend/.gitignore` or `frontend/.editorconfig`; keep both unified at the repository root.
- Do **not** duplicate `<TargetFramework>`, `<Nullable>`, or `<ImplicitUsings>` in individual `.csproj` files.
- Do **not** run `npm audit fix --force` in `frontend/`.
- Do **not** commit `.env`, `appsettings.Local.json`, `appsettings.Production.json`, keys, or connection strings (enforced by Gitleaks).

## Workflow & Issue Tracking (GitHub CLI)
- Never create `backlog.md` or `plan.md`. All stories and plans live in GitHub Issues via `gh`.
- All changes land through Pull Requests: the repository ruleset blocks direct pushes to `main` and `develop`.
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
- **Browser verification:** `playwright-cli` (system Chrome; use `--mobile` for responsive checks)

## Project Conventions & Expensive Decisions
<!-- Automatically updated when running /backlog and /pair -->
- **100% Online Web Operation:** Internal browser-based portal only; no offline sync or local queue mode.
- **Single Park, Single Currency & Spanish-Only UI:** One physical amusement park operating in one configured local timezone and currency (`NUMERIC(10, 2)`), with Spanish UI copy and English code/docs/GitHub issues.
- **Internal Staff Access Only:** No public visitor portal, self-registration, or online payment checkout.
- **Many-to-Many Operator–Ride Assignment (`employee_rides`):** A `RideOperator` can be assigned to one or more rides (or temporarily none upon creation), and a ride can have multiple assigned operators. `Admin` staff create/remove rides and manage assignments; operators edit their assigned ride details and schedules, sell tickets, and check in visitors for those rides.
- **Fixed-Duration Time Slots & Per-Slot Capacity:** Schedules define `slot_duration_minutes` and `slot_capacity`; slot availability is enforced dynamically against non-deleted tickets for `(ride_id, usage_date, usage_time)`.
- **Immediate Session Validation (No Token Blocklist):** Every authenticated request revalidates the `users` account and linked `employees` row through `SessionValidator`; deactivation/removal or employee soft-deletion invalidates existing JWTs on the next request, and current name/role claims are projected from the employee. There is no refresh-token store or token blocklist.
- **Browser-Based QR Vouchers & Check-In:** Tickets generate printable/downloadable vouchers with unique code + QR and are checked in via browser camera QR scan or manual code entry (no dedicated physical turnstile hardware integration).
- **Milestones Roadmap (GitHub Issues `#3`–`#16`):**
  - `M1: Access, Staff & Ride Catalog` (`#3`–`#7`) — complete
  - `M2: Visitors, Ticketing & Ride Check-In` (`#8`–`#12`) — complete
  - `M3: Operational & Financial Reports` (`#13`–`#16`) — next
