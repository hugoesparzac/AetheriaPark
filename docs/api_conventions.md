# API & Cross-Cutting Conventions — AetheriaPark

These conventions apply to every backend endpoint and its Angular consumer. Keep them in sync with the code when an API contract or cross-cutting policy changes.

## 1. Error Handling

- Domain exceptions are translated centrally by `AetheriaPark.API/Common/DomainExceptionHandler.cs`, an `IExceptionHandler` registered with `AddExceptionHandler` + `AddProblemDetails`.
- Controllers inherit `AetheriaParkControllerBase` and do **not** catch domain exceptions. The handler maps each business exception to a `ProblemDetails` response (status, Spanish `Title`, domain `Detail`).
- Unknown exceptions fall through to the built-in exception handler and return a generic `500 problem+json` without exposing stack traces or internal messages.
- `RideAccessDeniedException` returns `403` with a `problem+json` body; it no longer returns an empty body.
- `SaleNotFoundException` and `TicketNotFoundException` return `404`, `SaleAccessDeniedException` and `RideAccessDeniedException` return `403`, and `TicketActionNotAllowedException` / `SaleConcurrencyConflictException` return `409`; all use Spanish `ProblemDetails` bodies.
- `SaleDateWindowException` and `SaleRideUnavailableException` map to `400`; `SaleSlotUnavailableException` maps to `409`.
- Ticket purchase guards map `SaleTicketCountException` to `400` and `SaleTicketCodeConflictException` to `409`.
- Request validation uses `[ApiController]` model state plus FluentValidation through `ValidateRequestAsync`. Invalid requests return `ValidationProblemDetails` with Spanish UI messages.
- `ValidatePagination` rejects invalid `page` / `pageSize` values with `400 ValidationProblemDetails`.
- When adding a domain exception, register its mapping in `DomainExceptionHandler` and cover the HTTP status in the integration tests. Defensive mappings that HTTP validators cannot reach may be covered by a handler unit test instead.

## 2. Pagination

Directory endpoints return a paged envelope instead of a bare array:

```json
{
  "items": [],
  "page": 1,
  "pageSize": 10,
  "totalCount": 0,
  "totalPages": 0
}
```

- Query parameters: `page` (default `1`, minimum `1`) and `pageSize` (default `10`, allowed `10`, `30`, or `100`). Any other value returns `400`.
- Paged endpoints: `GET /api/buyers` (also accepts `search`, max 255 characters and trimmed before matching), `GET /api/employees`, `GET /api/rides`, `GET /api/users`, and `GET /api/sales` (`RideOperator` only; `search` matches ticket code, buyer name, or document number, max 255 characters and trimmed before matching).
- Sales history also exposes `GET /api/sales/{saleId}` for accessible sale detail (`404` for missing/canceled sales, `403` for sales outside the operator's visibility) and `GET /api/sales/context` returning `{ parkDate, windowEndDate, parkTimeZone }`; the Angular client formats purchase timestamps in `parkTimeZone`.
- Repositories expose `CountAsync` + `GetPageAsync`; every order must be deterministic and end with a unique tiebreaker (`ThenBy(entity => entity.Id)`).
- Count and page queries run sequentially against the same `DbContext`; never execute them concurrently.
- Collection includes combined with `Skip` / `Take` use `AsSplitQuery()`.
- Unpaged picker endpoints stay outside the envelope because selects need the complete catalog:
  - `GET /api/rides/options` (Admin only): `{ id, name, isActive }`
  - `GET /api/users/available-employees` (Admin only): `{ id, name, role }`
- Angular directories extend `shared/pagination/paged-directory.ts`, which owns `page`, `pageSize`, and `totalCount`, sequences loads, and clamps the page when `totalCount` shrinks. Services return `PagedResult<T>`.
- The shared `app-pagination` component renders the range, page-size selector, and previous/next controls. It hides when there are no records or everything fits on one default-size page, but keeps the pager visible for non-default page sizes so the selector remains reachable. Navigation uses `aria-disabled` to preserve focus.
- Pagination needs no database migration.

## 3. Logging

- Logging uses **Serilog.AspNetCore** configured from the `Serilog` section in `appsettings.json` and replaced by the bootstrap logger + `AddSerilog` in `Program.cs`.
- Sinks:
  - Console for every environment.
  - Daily rolling file `logs/aetheriapark-.log`, retaining 14 files, outside the `Testing` environment.
  - Tests run with console logging only and must not create log files.
- `UseSerilogRequestLogging` wraps `UseExceptionHandler` so domain exceptions handled by the API keep their real status code in request logs. It enriches request completion events with `UserId` and `Role` when a token is present.
- Warning-level events: mapped 4xx domain responses, rejected logins, and rate-limit rejections. Unhandled exceptions keep the built-in error path.
- Never log passwords, tokens, or full request bodies. Prefer structured message templates (`{Property}`) over string interpolation.

## 4. Rate Limiting

- Only the login endpoint is rate limited today: fixed window of **5 requests per minute per client IP**, no queue.
- Behind a reverse proxy, configure `ForwardedHeaders:KnownProxies` or `ForwardedHeaders:KnownIPNetworks` (and optionally `ForwardedHeaders:ForwardLimit`, default `1`) so the limiter sees the real client IP.
- When the client IP is unavailable (for example, a Unix-socket deployment), the limiter partitions by connection identifier. This avoids one shared bucket locking every client out, but a client that reconnects receives a fresh window.
- Rejections return `429 problem+json`, a `Retry-After` header derived from `MetadataName.RetryAfter`, and a warning log entry.
- A global API limiter is intentionally omitted for this internal portal. Revisit only as an explicit decision with tuning for integration tests.

## 5. DTO Mapping

- No AutoMapper. Each Business service exposes private manual `ToResponse` mapping methods; keep DTOs read-only records.
- Report queries (Admin only) project directly in the database with `Select` + `AsNoTracking()`; never load entity graphs and map them in memory.

## 6. Sales Ticket Actions

- Ticket action endpoints (`RideOperator` only) require a current assignment to each affected ticket's ride, even when the operator registered the sale:
  - `POST /api/sales/{saleId}/tickets/{ticketId}/reschedule` with `{ usageDate, usageTime }` returns `200 SaleTicketResponse`; both fields are required (a midnight `00:00` time is valid), and the endpoint returns `400` for validation/window/inactive ride, `403` for an unassigned ride, `404` for missing/canceled sale or ticket, and `409` for the 24-hour cutoff, single-reschedule/check-in guards, same/full/unavailable slot, or concurrency conflict.
  - `DELETE /api/sales/{saleId}/tickets/{ticketId}` returns `200 SaleTicketCancellationResponse { totalAmount, saleCanceled }`; cancellation is allowed on deactivated rides, rejects checked-in tickets and tickets at or under 24 hours, and soft-deletes the sale automatically when no active tickets remain.
  - `DELETE /api/sales/{saleId}` returns `204`; it validates every active ticket atomically and rejects the whole sale with `403`/`409` if any ticket is unassigned, checked in, or at or under 24 hours.
  - Sale and ticket action writes lock the affected ride rows in deterministic order inside one transaction and surface optimistic concurrency conflicts as `409`.
  - `SaleTicketResponse` exposes `rescheduleCount`, `checkedInAt`, and server-computed `canReschedule` / `canCancel` flags using the park clock. The Angular workspace disables ineligible actions with Spanish state labels and uses inline confirmations before ticket or full-sale cancellation.

## 7. Ride Check-In

- Check-in endpoints are `RideOperator` only and always require a current assignment to the selected station:
  - `GET /api/tickets/check-in/rides` returns the operator's active assigned stations as `200 [{ id, name }]`, ordered by name; unavailable or removed rides and soft-deleted assignments are excluded.
  - `POST /api/tickets/check-in` with `{ rideId, ticketCode }` returns `200 TicketCheckInResponse`: `{ ticketId, ticketCode, rideId, rideName, usageDate, usageTime, buyerFirstName, buyerLastName, buyerDocumentNumber, checkedInAt, parkTimeZone }`.
- `ticketCode` is trimmed and matched case-insensitively (normalized to uppercase) and may contain up to 32 characters after trimming; blank or longer codes return `400 ValidationProblemDetails`.
- Invalid check-ins return Spanish `ProblemDetails`:
  - `400` for a deactivated ride.
  - `403` for a station outside the operator's current assignments, including a ticket whose ride is not assigned to the operator.
  - `404` for a missing, canceled, or soft-deleted-ticket/sale code.
  - `409` for an already-used ticket, a ticket for a different ride than the selected station, another park date, no active matching schedule slot, a turn that has not started or has already ended, or an optimistic concurrency conflict.
- Check-in succeeds only on the current park date, inside the ticket's scheduled fixed-duration slot (`usage_time <= park_time < usage_time + slot_duration_minutes`), and with an active schedule that matches the day of week, contains the turn, and fits the whole slot. Success sets `checked_in_at` (UTC) and `checked_in_by_employee_id`, permanently blocking reuse, rescheduling, and cancellation.
- Check-in responses retain buyer details after the buyer is soft-deleted. A removed ride behaves as unassigned (`403`); only a currently active-but-deactivated station is reported as `400`. `checkedInAt` is stored and returned in UTC; clients format it with the returned `parkTimeZone`.

## 8. Reports

- All endpoints are `Admin` only:
  - `GET /api/reports/context` returns `{ parkDate, parkTimeZone, rides: [{ id, name, status }] }`, where `status` is `Active`, `Inactive`, or `Removed`; removed rides are included so historical per-ride counts reconcile with the all-rides total and are ordered by name.
  - `GET /api/reports/daily-tickets?date=YYYY-MM-DD&rideId={guid?}` returns `{ date, rideId, rideName, count }` counting non-canceled tickets of non-canceled sales whose purchase timestamp falls inside the requested park-local calendar day. Any past, present, or future date is accepted; `rideId` is optional (all rides) and removed rides remain valid filter values.
  - `GET /api/reports/daily-revenue?date=YYYY-MM-DD` returns `{ date, netAmount, saleCount }` summing `sales.total_amount` (a two-decimal JSON number) and counting non-canceled sales whose purchase timestamp falls inside the requested park-local calendar day. Empty days return `netAmount: 0.00` and `saleCount: 0`.
  - `GET /api/reports/monthly-revenue?month={1-12}&year={2000-2100}` returns `{ month, year, netAmount, saleCount }` for the requested park-local calendar month. Empty months return `netAmount: 0.00` and `saleCount: 0`.
  - `GET /api/reports/operator-assignments` returns `{ totalOperators, unassignedOperators, operators: [{ employeeId, fullName, documentNumber, email, assignedRideCount, rides: [{ rideId, name, status }] }] }` listing every active (non-deleted) `RideOperator` ordered by last name, first name, and id, with each operator's non-deleted assigned rides ordered by name and id. Deactivated rides keep `status: "Inactive"`, while `Admin` employees, removed employees, removed rides, and removed assignments are excluded; operators without assigned rides remain listed with an empty `rides` array and count toward `unassignedOperators`. With no active `RideOperator`, the endpoint returns zero totals and an empty `operators` array.
  - `GET /api/reports/top-monthly-buyer?month={1-12}&year={2000-2100}` returns `{ month, year, buyer: { buyerId, fullName, documentNumber, ticketCount, netAmount, status } | null }` for the requested park-local calendar month. The buyer is the one with the most non-canceled tickets of non-canceled sales whose purchase timestamp falls inside the month; ties break by highest net amount (sum of purchase-time `tickets.unit_price` snapshots), then buyer last name, first name, and id. Removed buyers remain eligible with `status: "Removed"` while active buyers report `status: "Active"`. Months without non-canceled tickets return `buyer: null`.
  - `GET /api/reports/top-selling-ride` returns `{ ride: { rideId, name, ticketCount, netRevenue, status } | null }` counting all non-canceled tickets of non-canceled sales recorded at or before the query instant; ties break by highest cumulative net ticket revenue (sum of purchase-time `tickets.unit_price` snapshots), then ride name and id. Deactivated and removed rides remain eligible with `status: "Inactive"` or `"Removed"`. With no non-canceled tickets the endpoint returns `ride: null`.
- The API derives an exclusive UTC window from the park time zone; `date` must use `yyyy-MM-dd` (the sentinel `9999-12-31` is rejected), `month` and `year` must be integers within range, and `rideId` must be a valid GUID, otherwise the request returns `400 ValidationProblemDetails` with Spanish messages. A valid but unknown ride id returns `404 ProblemDetails` titled `Atracción no encontrada`.

## 9. OpenAPI & Scalar

- `/openapi/v1.json` is mapped in `Development` and `Testing`; `/scalar/v1` is mapped only in `Development`. Production exposes neither.
- The document is OpenAPI 3.1.1 with a global Bearer security scheme. `POST /api/auth/login` is the only anonymous controller operation.
- All controller request bodies are required and documented as `application/json`; nullable request-body `oneOf` schemas and legacy content types are removed by an operation transformer.
- Success responses use `application/json`; errors use `application/problem+json`. `text/plain`, `text/json`, and `application/*+json` are removed from the generated document.
- Authentication failures return `ProblemDetails`: `401` from JWT `OnChallenge`, `403` from `OnForbidden` and domain access exceptions. `401` keeps `WWW-Authenticate: Bearer`.
- Login documents `429` with `Retry-After`; the fixed window is 5 requests per minute per client IP.
- Every controller operation has a stable `operationId` (`{Controller}_{Action}`), an XML `summary`, an `x-roles` extension, and a role line in the description; business-rule remarks are added where applicable.
- Tags are documented and ordered `Auth`, `Users`, `Employees`, `Rides`, `Schedules`, `Buyers`, `Sales`, `Tickets`, `Reports`; `RideSchedulesController` uses `[Tags("Schedules")]`.
- Scalar is configured with the `AetheriaPark API` title, Bearer preselected, C# `HttpClient` samples, the first tag open, and persistent authentication.
- `backend/tests/AetheriaPark.IntegrationTests/Common/OpenApiDocumentTests.cs` is the contract guardrail and runs in the backend CI test job. Update it when adding endpoints, response shapes, security metadata, or Scalar configuration.
- Add English XML `<summary>`/`<remarks>` to new controller actions and keep `[ProducesResponseType]` declarations aligned with actual status codes.
