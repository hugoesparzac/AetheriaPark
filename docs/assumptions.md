# System Assumptions — AetheriaPark

This document records the functional, security, data modeling, and reporting assumptions made for the **AetheriaPark** MVP to keep the design consistent and free of unnecessary complexity.

---

## 1. Domain & Scope Assumptions

- **Single Park Operation:** The system serves a single amusement park operating in one local timezone (configured at the application level, e.g., `America/Mexico_City`). There is no multi-tenancy or multi-branch support.
- **Currency:** All monetary values (`ticket_price`, `unit_price`, `total_amount`) use a single park currency stored as `NUMERIC(10, 2)`.
- **One Assigned Ride per Operator:** Each ride can have one or more `RideOperator` employees assigned to it, and each `RideOperator` is assigned to at most one ride (`assigned_ride_id`). `Admin` employees cannot be assigned to a ride. A `RideOperator` may temporarily have no assigned ride (e.g., before initial assignment or when a ride is retired) to avoid creation-order deadlocks.
- **Operating Schedules:** A ride can have one or more operating time blocks (e.g., `10:00–14:00` and `17:00–20:00`).
    - `day_of_week` is optional (`0` = Sunday through `6` = Saturday). A `NULL` value means the schedule applies every day.
    - Schedules do not cross midnight (`end_time > start_time`).
    - A ticket time slot (`usage_time`) is valid when `start_time <= usage_time < end_time` (boundary closing time is excluded so tickets are not sold for the exact closing minute).
    - Overlapping schedules for the same ride and day are rejected by business validation.
- **Sale & Ticket Cardinality:** One `Sale` belongs to one `Buyer`, is registered by one `RideOperator` (`Employee`), and contains one or more `Ticket` records. Because each `Ticket` belongs to a single `Sale`, every ticket belongs to a single buyer.
- **Historical Price Integrity:** `tickets.unit_price` stores a snapshot of `rides.ticket_price` at the time of purchase, and `sales.total_amount` stores the sum of its tickets. Changing a ride's price later never alters historical revenue reports.

---

## 2. Authentication & Authorization Assumptions

- **Internal Staff Only:** No public self-registration exists. Administrative employees (`Admin`) create `Employee` records and provision their `User` credentials.
- **Initial Bootstrap Account:** At least one initial `Admin` employee and linked `User` account are provisioned via an idempotent database seeder on first startup (credentials injected via environment variables / user secrets, never hardcoded).
- **Single Source of Truth for Roles:** The employee's role (`Admin` or `RideOperator`) lives on `employees.role` rather than being duplicated on `users`. JWT role claims are issued from `employees.role` during login, preventing role drift between the two tables.
- **Account Lifecycle:** An `Employee` may exist without a `User` account (`1` to `0..1`), but every `User` must belong to exactly one `Employee`. Deactivating a `User` (`is_active = false`) blocks login immediately without deleting historical sales linked to the employee.
- **Password Security:** Passwords are stored exclusively as salted hashes (`BCrypt`) and never returned in DTOs or logs.

---

## 3. Data Integrity, Auditing & Concurrency Assumptions

- **Primary Keys:** All tables use `UUID` primary keys generated with **UUIDv7** (`Guid.CreateVersion7()` in .NET 10) for sequential B-tree index locality and non-enumerable IDs.
- **Unique Ticket Codes:** `tickets.ticket_code` is generated in the backend using cryptographically secure randomness (`RandomNumberGenerator`) in a human-readable format (e.g., `AP-YYYYMMDD-XXXXXXXX`) and enforced with a database-level `UNIQUE` constraint.
- **Pragmatic Auditing (No Shadow Audit Tables):** Every table includes `created_at`, `updated_at`, `created_by`, and `updated_by`, automatically populated by a single EF Core `SaveChangesInterceptor`. `created_by` and `updated_by` are nullable `UUID` foreign keys to `users.id` (nullable to support initial seed data and system tasks).
- **Soft Deletes (`deleted_at`):** "Delete" operations across all CRUD (ABML) endpoints perform a soft delete by setting `deleted_at` (UTC timestamp) and applying EF Core global query filters (`deleted_at IS NULL`). This preserves referential integrity and ensures historical sales and financial reports remain accurate even after a ride, buyer, or employee is removed.
    - Soft-deleting a `Sale` cascades the soft delete to its associated `Ticket` rows so voided sales are excluded from revenue and ticket counts.
    - Uniqueness rules on mutable identifiers (`users.username`, `employees.document_number`, `buyers.document_number`, `rides.name`) use PostgreSQL partial unique indexes (`WHERE deleted_at IS NULL`), allowing re-creation after a logical deletion while keeping `tickets.ticket_code` globally unique.
- **Optimistic Concurrency:** Handled via PostgreSQL's native system column `xmin` mapped as a concurrency token in EF Core Fluent API—no extra `row_version` column is required.
- **Timestamps:** All `timestamptz` columns are stored in UTC. `usage_date` (`date`) and `usage_time` (`time`) represent wall-clock park date/time to match ride schedules cleanly without timezone shift bugs.

---

## 4. Reporting & Query Assumptions

- **Direct Database Projections:** All 7+ reporting queries execute aggregations directly in PostgreSQL and project into dedicated read-only DTOs (`AsNoTracking()`).
- **Date Filtering Semantics:**
    - _Tickets sold on a given date_ (all rides or a specific ride) and _sales revenue by day / month & year_ filter by `sales.sale_date` converted to the park's local date, excluding soft-deleted sales/tickets.
    - _Top buyer in a given month & year_ counts non-deleted `tickets` belonging to non-deleted `sales` in that month/year (ties broken by highest total amount spent, then alphabetically).
    - _Top-selling ride to date_ counts all non-deleted `tickets` across all time up to the query timestamp.
    - _Ride operators with assigned rides_ lists active (non-deleted) employees where `role = 'RideOperator'` along with their assigned ride (`LEFT JOIN` so unassigned operators are visible if needed, or filtered as required by the endpoint).

---

## 5. Explicitly Out of Scope (MVP)

- Payment gateway integration, cash register reconciliation, refunds/partial cancellations, or tax calculations.
- Ticket capacity limits per time slot or QR/barcode physical scanner hardware integration.
- Multi-park management, localization/i18n, or distributed caching (Redis).
