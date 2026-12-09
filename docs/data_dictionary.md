# Data Dictionary — AetheriaPark

Database engine: **PostgreSQL 16** (configured via EF Core Fluent API in `AetheriaPark.Data`).

---

## Global Schema Conventions

|Convention|Standard|
|---|---|
|**Naming**|Lowercase `snake_case` for all tables, columns, foreign keys, and indexes.|
|**Primary Keys**|`uuid` generated in application code using UUIDv7 (`Guid.CreateVersion7()`).|
|**Auditing Columns**|Every table includes `created_at`, `updated_at`, `created_by`, `updated_by`, and `deleted_at` (managed via EF Core `SaveChangesInterceptor`; actor IDs come from the JWT `userId` claim).|
|**Soft Deletes**|`deleted_at IS NULL` indicates an active row. Partial unique indexes allow re-registering mutable unique fields after logical deletion.|
|**Optimistic Concurrency**|Mapped to PostgreSQL's built-in `xmin` system column (not listed as a physical user column below).|
|**Delete Behavior**|All foreign keys use `ON DELETE RESTRICT` at the database level to prevent accidental physical cascades that could corrupt sales history.|

### Standard Audit Columns (Present on All Tables)

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`created_at`|`timestamptz`|No|`DEFAULT now()`|UTC timestamp when the record was created.|
|`updated_at`|`timestamptz`|Yes|—|UTC timestamp of the most recent update.|
|`created_by`|`uuid`|Yes|References `users(id)` (application-level)|User who created the record (`NULL` for system seeds).|
|`updated_by`|`uuid`|Yes|References `users(id)` (application-level)|User who last modified or soft-deleted the record.|
|`deleted_at`|`timestamptz`|Yes|—|UTC timestamp of logical deletion (`NULL` when active).|

---

## 1. `rides`

Stores the amusement park rides managed in the catalog by `Admin` staff and operated by assigned `RideOperator` staff.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique ride identifier.|
|`name`|`varchar(100)`|No|`UNIQUE` on `LOWER(name)` (where `deleted_at IS NULL`)|Display name of the ride, stored trimmed and unique ignoring case.|
|`description`|`varchar(500)`|Yes|—|Optional operational or visitor description.|
|`ticket_price`|`numeric(10,2)`|No|`CHECK (ticket_price > 0)`|Current ticket price for the ride (strictly positive).|
|`is_active`|`boolean`|No|`DEFAULT true`|Indicates whether the ride is currently open for ticket sales.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 2. `ride_schedules`

Defines the operating time blocks, fixed-duration slots, and per-slot capacities for each ride. Validated by `SaleService` and `TicketService` before issuing or rescheduling any ticket.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique schedule entry identifier.|
|`ride_id`|`uuid`|No|`FK -> rides(id)`|Ride to which this operating window belongs.|
|`day_of_week`|`smallint`|Yes|`CHECK (day_of_week IS NULL OR day_of_week BETWEEN 0 AND 6)`|`NULL` for every day; otherwise `0` (Sunday) to `6` (Saturday).|
|`start_time`|`time`|No|—|Opening time of the operating block (inclusive).|
|`end_time`|`time`|No|`CHECK (end_time > start_time)`|Closing time of the operating block (exclusive).|
|`slot_duration_minutes`|`integer`|No|`CHECK (slot_duration_minutes > 0)`|Fixed duration in minutes of each admission turn within the block (e.g., `30`, `60`).|
|`slot_capacity`|`integer`|No|`CHECK (slot_capacity > 0)`|Maximum number of active tickets allowed per `(ride_id, usage_date, usage_time)` slot.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 3. `employees`

Stores park personnel. Acts as the single source of truth for staff roles.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique employee identifier.|
|`first_name`|`varchar(100)`|No|—|Employee's given name(s).|
|`last_name`|`varchar(100)`|No|—|Employee's family name(s).|
|`document_number`|`varchar(30)`|No|`UNIQUE` (case-insensitive, where `deleted_at IS NULL`)|National ID / employee identification number (stored trimmed).|
|`email`|`varchar(255)`|No|`UNIQUE` (case-insensitive, where `deleted_at IS NULL`)|Work email address (stored trimmed and lowercase).|
|`phone`|`varchar(30)`|Yes|—|Contact phone number.|
|`role`|`varchar(30)`|No|`CHECK (role IN ('Admin', 'RideOperator'))`|Staff role controlling system permissions.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 4. `employee_rides`

Many-to-many join table assigning one or more rides to `RideOperator` employees (`Admin` employees cannot have active rows).

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique assignment identifier.|
|`employee_id`|`uuid`|No|`FK -> employees(id)`|`RideOperator` employee assigned to the ride.|
|`ride_id`|`uuid`|No|`FK -> rides(id)`|Assigned park ride.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 5. `users`

Stores authentication credentials managed by `Admin` staff. Each account belongs to exactly one employee, an employee has at most one active account, and soft-deleting an account frees both its username and employee for a replacement.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique user account identifier.|
|`employee_id`|`uuid`|No|`FK -> employees(id)`, `UNIQUE` (where `deleted_at IS NULL`)|Employee who owns this login account; only one active account per employee.|
|`username`|`varchar(50)`|No|`UNIQUE (LOWER(username))` (where `deleted_at IS NULL`)|Unique login identifier stored trimmed; uniqueness and sign-in lookup ignore case and surrounding whitespace.|
|`password_hash`|`varchar(255)`|No|—|Salted BCrypt password hash.|
|`is_active`|`boolean`|No|`DEFAULT true`|Allows revoking sign-in and existing sessions without soft-deleting the account; deactivated accounts keep their username.|
|`last_login_at`|`timestamptz`|Yes|—|UTC timestamp of the user's most recent successful authentication.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 6. `buyers`

Stores park visitors registered by `Admin` staff through the buyers directory or quick-registered by `RideOperator` staff within the ticket-sale flow before purchasing ride tickets.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique buyer identifier.|
|`first_name`|`varchar(100)`|No|—|Buyer's given name(s).|
|`last_name`|`varchar(100)`|No|—|Buyer's family name(s).|
|`document_number`|`varchar(30)`|No|`UNIQUE (LOWER(document_number))` (where `deleted_at IS NULL`)|Government ID or park visitor ID number; stored trimmed and unique ignoring case among active buyers.|
|`email`|`varchar(255)`|Yes|—|Optional email address.|
|`phone`|`varchar(30)`|Yes|—|Optional phone number.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 7. `sales`

Records ticket purchase transactions registered by a `RideOperator` for a `Buyer`.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique sale transaction identifier.|
|`buyer_id`|`uuid`|No|`FK -> buyers(id)`|Buyer who purchased the tickets.|
|`employee_id`|`uuid`|No|`FK -> employees(id)`|`RideOperator` employee who registered the sale.|
|`sale_date`|`timestamptz`|No|`DEFAULT now()`|UTC timestamp when the sale was completed (used for daily/monthly ticket volume and revenue reports).|
|`total_amount`|`numeric(10,2)`|No|`CHECK (total_amount >= 0)`|Net sale amount (sum of active non-deleted child `tickets.unit_price`).|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 8. `tickets`

Represents individual ride admission tickets issued within a `Sale`, supporting QR vouchers, single-time rescheduling, individual cancellation, and ride check-in.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique ticket identifier.|
|`sale_id`|`uuid`|No|`FK -> sales(id)`|Parent sale transaction (determines the ticket's single `Buyer`).|
|`ride_id`|`uuid`|No|`FK -> rides(id)`|Ride that this ticket grants access to.|
|`ticket_code`|`varchar(32)`|No|`UNIQUE` (global)|Cryptographically generated unique ticket code (e.g., `AP-20261129-XXXXXXXX`) encoded in the QR voucher.|
|`usage_date`|`date`|No|—|Scheduled park calendar date for using the ticket (within 7 days of purchase/reschedule).|
|`usage_time`|`time`|No|—|Scheduled admission turn start time; must match a valid `ride_schedules` slot with available capacity.|
|`unit_price`|`numeric(10,2)`|No|`CHECK (unit_price >= 0)`|Price snapshot copied from `rides.ticket_price` at purchase time.|
|`reschedule_count`|`smallint`|No|`DEFAULT 0`, `CHECK (reschedule_count IN (0, 1))`|Tracks whether the ticket has already used its single allowed reschedule.|
|`checked_in_at`|`timestamptz`|Yes|`CHECK ((checked_in_at IS NULL) = (checked_in_by_employee_id IS NULL))`|UTC timestamp when visitor check-in was validated (`NULL` until used).|
|`checked_in_by_employee_id`|`uuid`|Yes|`FK -> employees(id)`|`RideOperator` employee who validated visitor check-in at the ride.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## Index Summary (Supporting Business Rules & Reports)

|Table|Index Name|Columns|Purpose|
|---|---|---|---|
|`rides`|`ux_rides_name_active`|`(LOWER(name))` WHERE `deleted_at IS NULL`|Prevents duplicate active ride names ignoring case.|
|`ride_schedules`|`ix_ride_schedules_ride_day_time`|`(ride_id, day_of_week, start_time, end_time)`|Fast schedule and slot lookup during ticket sales and rescheduling.|
|`employees`|`ux_employees_document_active`|`(LOWER(document_number))` WHERE `deleted_at IS NULL`|Prevents duplicate active employee IDs ignoring case.|
|`employees`|`ux_employees_email_active`|`(LOWER(email))` WHERE `deleted_at IS NULL`|Prevents duplicate active employee emails ignoring case.|
|`employees`|`ix_employees_role`|`(role)`|Optimizes active `RideOperator` filtering in staffing report.|
|`employee_rides`|`ux_employee_rides_employee_ride_active`|`(employee_id, ride_id)` WHERE `deleted_at IS NULL`|Prevents duplicate active operator-to-ride assignments.|
|`employee_rides`|`ix_employee_rides_ride_id`|`(ride_id)`|Optimizes lookup of operators assigned to a ride.|
|`users`|`ux_users_employee_id_active`|`(employee_id)` WHERE `deleted_at IS NULL`|Enforces 1-to-1 active user per employee.|
|`users`|`ux_users_username_active`|`(LOWER(username))` WHERE `deleted_at IS NULL`|Prevents duplicate active usernames ignoring case and supports case-insensitive login lookup.|
|`buyers`|`ux_buyers_document_active`|`(LOWER(document_number))` WHERE `deleted_at IS NULL`|Prevents duplicate active buyer document numbers ignoring case.|
|`sales`|`ix_sales_sale_date`|`(sale_date)`|Optimizes daily/monthly ticket volume and revenue reports by purchase date.|
|`sales`|`ix_sales_buyer_sale_date`|`(buyer_id, sale_date)`|Optimizes top buyer per month/year report.|
|`sales`|`ix_sales_employee_id`|`(employee_id)`|Optimizes sales lookup by operator.|
|`tickets`|`ux_tickets_ticket_code`|`(ticket_code)`|Enforces globally unique ticket identification codes and fast check-in lookup.|
|`tickets`|`ix_tickets_sale_id`|`(sale_id)`|Optimizes sale detail loading and cascading sale cancellation.|
|`tickets`|`ix_tickets_ride_slot_active`|`(ride_id, usage_date, usage_time)` WHERE `deleted_at IS NULL`|Optimizes per-slot capacity validation during sales and rescheduling over active tickets only.|
|`tickets`|`ix_tickets_ride_id`|`(ride_id)`|Optimizes tickets-by-ride and top-selling ride reports.|
|`tickets`|`ix_tickets_checked_in_by_employee_id`|`(checked_in_by_employee_id)`|Optimizes check-in audit lookups by the validating operator.|
