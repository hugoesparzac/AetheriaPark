# Contributing to AetheriaPark

Thank you for contributing to **AetheriaPark**. This guide outlines the workflow, coding standards, and quality checks enforced across this monorepo (**.NET 10** backend and **Angular** frontend).

---

## 1. Local Environment Setup

Before making any changes, install the repository dependencies, start PostgreSQL, and attach the local Git hooks:

```bash
git clone https://github.com/hugoesparzac/AetheriaPark.git
cd AetheriaPark

# Restore local .NET tools (Husky.Net) and install Git hooks
dotnet tool restore
dotnet husky install

# Start local PostgreSQL container
cp .env.example .env
docker compose up -d

# Restore backend packages
dotnet restore backend/AetheriaPark.slnx

# Install frontend packages
npm --prefix frontend ci
```

---

## 2. Branching Strategy & Naming

Create feature, fix, or docs branches from `develop`; `main` only receives promotion PRs from `develop`. Direct pushes to `develop` and `main` are rejected by the repository ruleset.

**Required format:**
`<type>/<kebab-case-description>`

* **Allowed types:** `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `chore`, `ci`, `hotfix`
* **Examples:**
  * `feat/sales-schedule-validation`
  * `fix/monthly-sales-report`
  * `refactor/rides-service-dtos`
  * `test/tickets-unique-code`

Invalid branch names are blocked automatically by the `pre-push` hook and the PR CI workflow.

---

## 3. Commit Message Guidelines

All commits must follow [Conventional Commits](https://www.conventionalcommits.org/):

```text
<type>(<optional-scope>): <short description>

<optional body separated by a blank line>
```

* **Allowed types:** `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `chore`, `ci`
* **Title length:** Maximum **72 characters**.
* **Blank line rule:** If you include a commit body or bullet points, line 2 **must** be completely empty.
* **Suggested scopes:** `api`, `business`, `data`, `frontend`, `auth`, `users`, `employees`, `buyers`, `rides`, `sales`, `tickets`, `reports`, `docker`, `ci`, `docs`.

**Examples:**

```text
feat(sales): validate ride operating hours before issuing ticket

- Reject ticket creation outside active ride schedule
- Add xUnit test cases for boundary hours
```

```text
feat(frontend): add role guards for ride operators and admins
```

---

## 4. Architecture & Coding Standards

Formatting is unified at the repository root via `.editorconfig` and `.gitattributes` (UTF-8, `LF` line endings).

### Language Convention
* **Code in English:** Namespaces, classes, methods, DTOs, roles (`Admin`, `RideOperator`), endpoints, database objects, `Features/` folders, branch names, and commit messages must be in **English**.
* **UI Copy:** Spanish is allowed only for user-facing interface text (labels, buttons, user-visible validation messages).

### Backend (`backend/`)
* **Architecture:** 3-layer **N-Tier** (`AetheriaPark.API` -> `AetheriaPark.Business` -> `AetheriaPark.Data`) organized **by feature** under `Features/`.
* **Layer Boundaries:** `AetheriaPark.API` must not reference `AetheriaPark.Data` directly. Register data services through `AetheriaPark.Business`. Controllers return Business-layer DTOs and never expose Data entities.
* **Audit Attribution:** The audit interceptor populates `created_by`/`updated_by` from the authenticated JWT `userId` claim.
* **Compiler & Analyzers:** `backend/Directory.Build.props` enforces `net10.0`, `Nullable`, `AnalysisLevel=latest-all`, and `TreatWarningsAsErrors=true`. Fix all warnings before pushing.
* **Data Access & Validation:** Follow the schema specs in `docs/` (`snake_case`, UUIDv7 PKs, `SaveChangesInterceptor` for audit/soft-delete fields, `xmin` concurrency). Use EF Core Fluent API configurations per feature (avoid Data Annotations for schema mapping) and FluentValidation for input validation.
* **Reporting Queries:** Resolve aggregate reports with direct database projections into read-only DTOs (`AsNoTracking()`) rather than loading full entities into memory.
* **Testing:** Add unit tests (`[Fact]` / `[Theory]`) in `AetheriaPark.UnitTests` and integration tests in `AetheriaPark.IntegrationTests` using **xUnit**.

### Frontend (`frontend/`)
* **Architecture:** Feature-Based structure (`core/`, `shared/`, `features/`).
* **State & Forms:** Prefer Angular **Signals** and **Reactive Forms**.
* **Access Control:** Protect routes with role guards (`admin.guard.ts` / `ride-operator.guard.ts`) matching backend authorization (`Admin` / `RideOperator`).
* **Portal Layout:** Desktop sidebar navigation plus sign-out button; at `≤760px` a topbar hamburger hosts role navigation and sign-out.
* **Style & Linting:** Follow ESLint (`@angular-eslint`) and Prettier rules (`frontend/.prettierrc`).
* **Testing:** Add or update unit tests using **Vitest**.

---

## 5. Automated Git Hooks (Husky.Net)

Hooks run automatically from the repository root:

* **`pre-commit`:** Runs `dotnet format` (whitespace & style) on staged `.cs` files, and Prettier + ESLint on staged Angular files.
* **`commit-msg`:** Enforces Conventional Commits and blank-line formatting.
* **`pre-push`:** Validates the branch name, runs Roslyn analyzers and `dotnet build` on the backend, and runs `lint` + `build` on the frontend.

> Do not bypass hooks with `--no-verify`; CI runs the same checks and will reject non-compliant PRs.

---

## 6. Local Verification Before Opening a PR

Run the checks matching the scope of your changes from the repository root:

### Backend
```bash
dotnet format backend/AetheriaPark.slnx --verify-no-changes
dotnet build backend/AetheriaPark.slnx --configuration Release
dotnet test backend/AetheriaPark.slnx --no-build --configuration Release
```

### Frontend
```bash
npm --prefix frontend run format:check
npm --prefix frontend run lint
npm --prefix frontend run build
npm --prefix frontend test -- --watch=false
```

---

## 7. Pull Request Process

1. Open a Pull Request targeting `develop` (or `main`) using the repository's `.github/pull_request_template.md`.
2. Ensure the **PR title** also follows Conventional Commits (validated by `pr-title-check.yml`).
3. Link the related issue in the PR description using `Closes #<issue-number>` when the PR completes it, or `Refs #<issue-number>` while it remains open until release.
4. Keep `docs/` updated whenever a schema or business-rule change is introduced.
5. Confirm all required CI checks pass:
   * **Backend CI** (runs on changes under `backend/**`)
   * **Frontend CI** (runs on changes under `frontend/**`)
   * **PR Checks** (title, branch name, and all commit messages)
   * **Secret Scan** (Gitleaks — never commit `.env` files, connection strings, or keys)
