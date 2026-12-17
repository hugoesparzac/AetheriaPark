# System Assumptions — AetheriaPark

This document records the functional, security, data modeling, and reporting assumptions agreed upon for **AetheriaPark** to keep the domain design consistent and unambiguous. HTTP-level contracts (error mapping, pagination, logging, and rate limiting) live in [`api_conventions.md`](api_conventions.md).

---

## 1. Domain & Scope Assumptions

- **Single Park & Online Operation:** The system serves a single amusement park operating 100% online in one configured local timezone (e.g., `America/Mexico_City`) with a Spanish-only user interface. There is no multi-tenancy, multi-branch support, or offline mode.
- **Currency:** All monetary values (`ticket_price`, `unit_price`, `total_amount`) use a single park currency stored as `NUMERIC(10, 2)`. Ride ticket prices are strictly positive (`ticket_price > 0`); ticket and sale amounts are non-negative.
- **Ride Catalog & Many-to-Many Operator Assignments:**
    - `Admin` employees create, view, edit, and remove/deactivate park rides (`rides`) and manage staff ride assignments (`employee_rides`).
    - Ride names are stored trimmed and are unique ignoring case among active (non-deleted) rides, enforced by business validation and a partial unique index on `LOWER(name)`.
    - Each `Ride` can have one or more `RideOperator` employees assigned to it, and each `RideOperator` can be assigned to one or more rides (or temporarily zero rides before initial assignment). `Admin` employees cannot be assigned to rides.
    - A `RideOperator` can view and edit **only** the rides assigned to them, configure their schedules/capacities, sell tickets for them, and validate visitor check-in on them.
- **Staff Management & Lifecycle:**
    - `Admin` employees register, edit, and remove employees. Text fields are stored trimmed and `email` is normalized to lowercase; active `document_number` and `email` are unique ignoring case.
    - `Admin` employees cannot hold ride assignments; switching a `RideOperator` to `Admin` clears their active assignments.
    - An `Admin` cannot remove their own employee record or change their own role from `Admin` to `RideOperator`.
    - Removing an employee soft-deletes active `employee_rides` rows and the linked `users` account, allowing the document number and email to be reused. Removing a ride clears its active operator assignments and soft-deletes its active schedules.
- **Operating Schedules, Fixed-Duration Slots & Capacity:** A ride can have one or more operating time blocks (e.g., `10:00–14:00` and `17:00–20:00`):
    - `day_of_week` is optional (`0` = Sunday through `6` = Saturday). A `NULL` value means the schedule applies every day.
    - Schedules do not cross midnight (`end_time > start_time`), and overlapping schedules for the same ride and day (including daily `NULL` schedules) are rejected by business validation.
    - Each schedule defines a fixed `slot_duration_minutes` (`> 0`, e.g., `30` or `60`) and `slot_capacity` (`> 0`). The window duration (`end_time - start_time`) must fit at least one slot and be an exact multiple of `slot_duration_minutes`, so no unusable trailing minutes are stored.
    - A ticket time slot (`usage_time`) is valid when `start_time <= usage_time < end_time`, aligns to a fixed-duration slot offset from `start_time` (`(usage_time - start_time)` is an exact multiple of `slot_duration_minutes` and `usage_time + slot_duration_minutes <= end_time`), and the count of active (non-deleted) tickets for `(ride_id, usage_date, usage_time)` is strictly less than `slot_capacity`.
- **Buyer Management by Role:** `Admin` employees have full CRUD over `buyers` through the admin buyers directory (register, search, edit, soft-delete). `RideOperator` employees can only select existing buyers or quick-register new ones inside the ticket-sale flow, with no standalone buyers directory access and no edit or delete permissions.
- **Sale & Ticket Cardinality:** One `Sale` belongs to one `Buyer`, is registered by one `RideOperator` (`Employee`), and contains one or more `Ticket` records for active rides assigned to that operator. Because each `Ticket` belongs to a single `Sale`, every ticket belongs to a single buyer.
- **Sale History Visibility:** `RideOperator` employees can list and inspect only active sales they registered or that contain active tickets for rides currently assigned to them. Sales are paged newest first and searchable by ticket code, buyer name, or document number; purchase timestamps are displayed in the configured park time zone. Missing or canceled sales return `404`, and sales outside the operator's visibility return `403`. Sales stay readable after their buyer is soft-deleted, registering operators keep access to their own sales after a ride is soft-deleted, and cross-operator visibility still requires a current active ride assignment; canceled sales and tickets are excluded. A sale visible through any assigned-ride ticket exposes all of its active tickets, including tickets for other rides.
- **7-Day Advance Window:** Tickets may only be purchased or rescheduled for a scheduled slot within **7 calendar days** from the current park date/time (`current_park_date <= usage_date <= current_park_date + 7 days` and scheduled date/time not in the past).
- **Historical Price Integrity:** `tickets.unit_price` stores a snapshot of `rides.ticket_price` at the time of purchase, and `sales.total_amount` stores the sum of its active (non-deleted) child tickets. Changing a ride's price later never alters historical revenue reports.
- **Ticket Vouchers, Rescheduling, Cancellation & Check-In:**
    - Each issued ticket generates a printable/downloadable voucher containing its globally unique `ticket_code` and QR representation.
    - Vouchers show the park name, ride name, buyer full name and document number, scheduled usage date and time slot, unit price snapshot, and the human-readable ticket code; the QR encodes the raw `ticket_code` so browser check-in needs no URL parsing. Printable passes isolate themselves from the portal workspace, and the downloaded PNG card is named `boleto-<ticket_code>.png`.
    - **Single Reschedule (`> 24h`):** An unused (`checked_in_at IS NULL`), non-canceled (`deleted_at IS NULL`) ticket may be rescheduled **at most once** (`reschedule_count` increments from `0` to `1`) to another valid slot of the same ride within the 7-day advance window with available capacity, provided **more than 24 hours** remain before the ticket's currently scheduled park date/time. Rescheduling requires the ride to be currently assigned and active.
    - **Individual or Full Cancellation (`> 24h`):** Either an individual ticket or an entire sale can be canceled (soft-deleted) only when **more than 24 hours** remain before the scheduled park date/time of every affected ticket and none of the affected tickets have been checked in. Cancellation requires a current ride assignment but remains allowed after the ride is deactivated. Canceling an individual ticket frees its slot capacity, recalculates `sales.total_amount`, and automatically soft-deletes the parent `Sale` if no active tickets remain. Full-sale cancellation is atomic: if any active ticket is ineligible, no ticket or sale is modified.
    - **Ride Check-In:** A `RideOperator` validates visitor admission on their assigned active rides by entering `ticket_code` or scanning its QR from the browser, with the station fixed to the selected assigned ride. Check-in is valid only on the current park date and inside the ticket's scheduled fixed-duration slot (`usage_time <= park_time < usage_time + slot_duration_minutes`) backed by an active schedule matching the day of week, containing the turn, and fitting the whole slot. The code is trimmed and matched case-insensitively; an unused, non-canceled ticket is required, buyer details remain readable after the buyer is soft-deleted, and a removed ride behaves as unassigned. Valid check-in sets `checked_in_at` (UTC) and `checked_in_by_employee_id`, permanently locking the ticket against re-entry, rescheduling, or cancellation; concurrent duplicate check-ins surface one success and one `409`.

---

## 2. Authentication & Authorization Assumptions

- **Internal Staff Only:** No public self-registration exists. Administrative employees (`Admin`) create `Employee` records and create, edit, deactivate, or remove their `User` credentials.
- **Initial Bootstrap Account:** At least one initial `Admin` employee and linked `User` account are provisioned via an idempotent database seeder on first startup (credentials injected via environment variables / user secrets, never hardcoded).
- **Single Source of Truth for Roles:** The employee's role (`Admin` or `RideOperator`) lives on `employees.role` rather than being duplicated on `users`. JWT role claims are issued from `employees.role` during login, and every authenticated request re-reads the linked employee to project the current name/role, so role changes take effect immediately.
- **Account Lifecycle:** An `Employee` may exist without a `User` account (`1` to `0..1`), but every `User` must belong to exactly one `Employee`, and an employee has at most one active account. Usernames are stored trimmed and are unique ignoring case among non-deleted accounts; deactivated accounts keep their username, while removing an account frees both the username and the employee for a new account without deleting the employee. Deactivating an account blocks login immediately and invalidates existing sessions on the next authenticated request; removing an employee soft-deletes the linked `User` account. Admins cannot deactivate or remove their own signed-in account.
- **Per-Request Session Validation:** JWT validation re-checks that the token's `userId` still maps to an active `User` whose linked `Employee` is not soft-deleted. Invalid sessions return `401`; valid sessions receive the employee's current name and role. Deactivation, removal, and employee removal therefore revoke existing tokens without a token blocklist or refresh-token store.
- **Password Security:** Passwords are stored exclusively as salted hashes (`BCrypt`) and never returned in DTOs or logs. Passwords must be 8–128 characters and include at least one uppercase letter, one lowercase letter, one digit, and one special character; on edit a blank password keeps the current hash.

---

## 3. Data Integrity, Auditing & Concurrency Assumptions

- **Primary Keys:** All tables use `UUID` primary keys generated with **UUIDv7** (`Guid.CreateVersion7()` in .NET 10) for sequential B-tree index locality and non-enumerable IDs.
- **Unique Ticket Codes:** `tickets.ticket_code` is generated in the backend using cryptographically secure randomness (`RandomNumberGenerator`) in a human-readable format (e.g., `AP-YYYYMMDD-XXXXXXXX`) and enforced with a database-level `UNIQUE` constraint.
- **Pragmatic Auditing (No Shadow Audit Tables):** Every table includes `created_at`, `updated_at`, `created_by`, and `updated_by`, automatically populated by a single EF Core `SaveChangesInterceptor` from the authenticated JWT `userId` claim. `created_by` and `updated_by` are nullable `UUID` application-level references to `users.id` (nullable to support initial seed data and system tasks).
- **Soft Deletes (`deleted_at`):** Delete/cancel operations across all endpoints perform a soft delete by setting `deleted_at` (UTC timestamp) and applying EF Core global query filters (`deleted_at IS NULL`). This preserves referential integrity and ensures historical sales and financial reports remain accurate even after a ride, buyer, or employee is removed.
    - Soft-deleting a `Sale` cascades the soft delete to all its remaining active `Ticket` rows so canceled sales are excluded from revenue, ticket counts, and slot occupancy.
    - Uniqueness rules on mutable identifiers and active links (`users.username` indexed on `LOWER(username)`, `users.employee_id`, `employees.document_number`, `employees.email`, `employee_rides(employee_id, ride_id)`, `buyers.document_number` indexed on `LOWER(document_number)`, `rides.name` indexed on `LOWER(name)`, and employee document/email indexed on `LOWER(document_number)`/`LOWER(email)`) use PostgreSQL partial unique indexes (`WHERE deleted_at IS NULL`), allowing re-creation after a logical deletion while keeping `tickets.ticket_code` globally unique.
    - Employee text fields are stored trimmed and email is normalized to lowercase; active document number and email uniqueness is case-insensitive.
    - Buyer text fields are stored trimmed; optional `email` is normalized to lowercase (blank `email`/`phone` stored as `NULL`) and active document-number uniqueness ignores case.
- **Optimistic Concurrency:** Handled via PostgreSQL's native system column `xmin` mapped as a concurrency token in EF Core Fluent API—no extra `row_version` column is required.
- **Timestamps:** All `timestamptz` columns are stored in UTC. `usage_date` (`date`) and `usage_time` (`time`) represent wall-clock park date/time to match ride schedules and 24h/7-day rules cleanly without timezone shift bugs.

---

## 4. Reporting & Query Assumptions (`Admin` Only)

- **Role Restriction & Direct Database Projections:** All 7 reporting queries are accessible exclusively to `Admin` users, execute aggregations directly in PostgreSQL, and project into dedicated read-only DTOs (`AsNoTracking()`).
- **Date Filtering & Aggregation Semantics:**
    - _Tickets sold on a given date_ (all rides or a specific ride) counts non-deleted `tickets` belonging to non-deleted `sales` filtered by **purchase date** (`sales.sale_date` converted to the park's local calendar date).
    - _Park day boundaries_ convert the park-local calendar date into a UTC `[start, endExclusive)` window using the configured park time zone; the configured zone must not observe a DST transition at local midnight (e.g., `America/Mexico_City`).
    - _Sales revenue by day / month & year_ sums net revenue of non-deleted `sales` (`sales.total_amount`, equal to the sum of non-deleted child `tickets.unit_price`) filtered by `sales.sale_date` in the park's local timezone.
    - _Ride operators with assigned rides_ lists active (non-deleted) employees where `role = 'RideOperator'` ordered by last name, first name, and id alongside all their non-deleted assigned rides via `employee_rides` (`LEFT JOIN` so operators temporarily without assigned rides remain visible). Removed rides and removed assignments are excluded while deactivated rides remain listed as `Inactive`; `Admin` employees and removed employees never appear, and the report computes the active-operator and unassigned-operator totals.
    - _Top buyer in a given month & year_ counts non-deleted `tickets` belonging to non-deleted `sales` whose `sales.sale_date` falls inside the park-local calendar month (converted to a UTC `[start, endExclusive)` window), sums the net amount spent from the purchase-time `tickets.unit_price` snapshots, and orders by ticket count, then net amount, then buyer last name, first name, and id. Removed buyers remain eligible and are reported with their `Removed` lifecycle status; scheduled usage dates, reschedules, check-ins, later ride price edits, and later buyer/ride/operator removals do not alter historical totals. When no non-deleted tickets match the month, the report returns an empty outcome.
    - _Top-selling ride to date_ counts all non-deleted `tickets` belonging to non-deleted `sales` with `sales.sale_date` at or before the query instant (park clock), sums cumulative net ticket revenue from the purchase-time `tickets.unit_price` snapshots, and orders by ticket count, then net revenue, then ride name and id. Deactivated and removed rides remain eligible and are reported with their `Inactive`/`Removed` lifecycle status; individually canceled tickets and canceled sales are excluded. When no non-deleted tickets have been sold, the report returns an empty outcome.

---

## 5. Explicitly Out of Scope

- Online payment gateway integration, cash register reconciliation, partial monetary fee penalties, or tax calculations.
- Dedicated physical turnstile/barcode hardware integration (check-in is browser-based via manual code entry or camera QR scan).
- Multi-park management, public visitor web portal, offline sync, localization/i18n beyond Spanish UI copy, or distributed caching (Redis).
