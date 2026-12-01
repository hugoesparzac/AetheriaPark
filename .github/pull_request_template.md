## Description
<!-- Briefly describe the feature, fix, or refactor implemented -->

Closes # <!-- use Refs #<issue> while the issue stays open until release -->

## Scope
- [ ] Backend (`backend/`)
- [ ] Frontend (`frontend/`)
- [ ] Docs / CI / Docker

## Backend Checklist (if applicable)
- [ ] Changes organized by feature under `Features/` (`AetheriaPark.API`, `AetheriaPark.Business`, `AetheriaPark.Data`)
- [ ] Business rules, FluentValidation, and role authorization (`RideOperator` / `Admin`) enforced
- [ ] EF Core Fluent API configurations, migrations, and `docs/` updated (if schema changed)
- [ ] Unit / Integration tests (`[Fact]` / `[Theory]`) added in `AetheriaPark.UnitTests` / `AetheriaPark.IntegrationTests`
- [ ] Verified locally with `dotnet format backend/AetheriaPark.slnx --verify-no-changes` and `dotnet test backend/AetheriaPark.slnx`

## Frontend Checklist (if applicable)
- [ ] Feature organized under `frontend/src/app/features/` with role guards (`admin.guard.ts` / `ride-operator.guard.ts`) applied where needed
- [ ] Unit tests (Vitest) added or updated
- [ ] Verified locally with `npm --prefix frontend run format:check`, `npm --prefix frontend run lint`, `npm --prefix frontend run build`, and `npm --prefix frontend test -- --watch=false`
