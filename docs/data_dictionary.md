# Data Dictionary — AetheriaPark

Database engine: **PostgreSQL 16** (configured via EF Core Fluent API in `AetheriaPark.Data`).

---

## Global Schema Conventions

|Convention|Standard|
|---|---|
|**Naming**|Lowercase `snake_case` for all tables, columns, foreign keys, and indexes.|
|**Primary Keys**|`uuid` generated in application code using UUIDv7 (`Guid.CreateVersion7()`).|
|**Auditing Columns**|Every table includes `created_at`, `updated_at`, `created_by`, `updated_by`, and `deleted_at` (managed via EF Core `SaveChangesInterceptor`).|
|**Soft Deletes**|`deleted_at IS NULL` indicates an active row. Partial unique indexes allow re-registering mutable unique fields after logical deletion.|
|**Optimistic Concurrency**|Mapped to PostgreSQL's built-in `xmin` system column (not listed as a physical user column below).|
|**Delete Behavior**|All foreign keys use `ON DELETE RESTRICT` at the database level to prevent accidental physical cascades that could corrupt sales history.|

### Standard Audit Columns (Present on All Tables)

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`created_at`|`timestamptz`|No|`DEFAULT now()`|UTC timestamp when the record was created.|
|`updated_at`|`timestamptz`|Yes|—|UTC timestamp of the most recent update.|
|`created_by`|`uuid`|Yes|`FK -> users(id)`|User who created the record (`NULL` for system seeds).|
|`updated_by`|`uuid`|Yes|`FK -> users(id)`|User who last modified or soft-deleted the record.|
|`deleted_at`|`timestamptz`|Yes|—|UTC timestamp of logical deletion (`NULL` when active).|

---

## 1. `rides`

Stores the amusement park rides available for ticket sales.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique ride identifier.|
|`name`|`varchar(100)`|No|`UNIQUE` (where `deleted_at IS NULL`)|Display name of the ride.|
|`description`|`varchar(500)`|Yes|—|Optional operational or visitor description.|
|`ticket_price`|`numeric(10,2)`|No|`CHECK (ticket_price >= 0)`|Current ticket price for the ride.|
|`is_active`|`boolean`|No|`DEFAULT true`|Indicates whether the ride is currently open for ticket sales.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 2. `ride_schedules`

Defines the operating time blocks for each ride. Checked by `VentaService` before issuing any ticket.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique schedule entry identifier.|
|`ride_id`|`uuid`|No|`FK -> rides(id)`|Ride to which this operating window belongs.|
|`day_of_week`|`smallint`|Yes|`CHECK (day_of_week IS NULL OR day_of_week BETWEEN 0 AND 6)`|`NULL` for every day; otherwise `0` (Sunday) to `6` (Saturday).|
|`start_time`|`time`|No|—|Opening time of the operating block (inclusive).|
|`end_time`|`time`|No|`CHECK (end_time > start_time)`|Closing time of the operating block (exclusive).|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 3. `employees`

Stores park personnel. Acts as the single source of truth for staff roles.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique employee identifier.|
|`first_name`|`varchar(100)`|No|—|Employee's given name(s).|
|`last_name`|`varchar(100)`|No|—|Employee's family name(s).|
|`document_number`|`varchar(30)`|No|`UNIQUE` (where `deleted_at IS NULL`)|National ID / employee identification number.|
|`email`|`varchar(255)`|No|`UNIQUE` (where `deleted_at IS NULL`)|Work email address.|
|`phone`|`varchar(30)`|Yes|—|Contact phone number.|
|`role`|`varchar(30)`|No|`CHECK (role IN ('Admin', 'RideOperator'))`|Staff role controlling system permissions.|
|`assigned_ride_id`|`uuid`|Yes|`FK -> rides(id)`, `CHECK (role <> 'Admin' OR assigned_ride_id IS NULL)`|Ride assigned to a `RideOperator`; always `NULL` for `Admin`.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 4. `users`

Stores authentication credentials provisioned by `Admin` staff and linked 1-to-1 with an `employees` record.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique user account identifier.|
|`employee_id`|`uuid`|No|`FK -> employees(id)`, `UNIQUE` (where `deleted_at IS NULL`)|Employee who owns this login account.|
|`username`|`varchar(50)`|No|`UNIQUE` (where `deleted_at IS NULL`)|Unique login identifier.|
|`password_hash`|`varchar(255)`|No|—|Salted BCrypt password hash.|
|`is_active`|`boolean`|No|`DEFAULT true`|Allows revoking login access without soft-deleting the account.|
|`last_login_at`|`timestamptz`|Yes|—|UTC timestamp of the user's most recent successful authentication.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 5. `buyers`

Stores park visitors registered by `Admin` staff before purchasing ride tickets.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique buyer identifier.|
|`first_name`|`varchar(100)`|No|—|Buyer's given name(s).|
|`last_name`|`varchar(100)`|No|—|Buyer's family name(s).|
|`document_number`|`varchar(30)`|No|`UNIQUE` (where `deleted_at IS NULL`)|Government ID or park visitor ID number.|
|`email`|`varchar(255)`|Yes|—|Optional email address.|
|`phone`|`varchar(30)`|Yes|—|Optional phone number.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 6. `sales`

Records ticket purchase transactions registered by a `RideOperator` for a `Buyer`.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique sale transaction identifier.|
|`buyer_id`|`uuid`|No|`FK -> buyers(id)`|Buyer who purchased the tickets.|
|`employee_id`|`uuid`|No|`FK -> employees(id)`|`RideOperator` employee who registered the sale.|
|`sale_date`|`timestamptz`|No|`DEFAULT now()`|UTC timestamp when the sale was completed (used for daily/monthly revenue reports).|
|`total_amount`|`numeric(10,2)`|No|`CHECK (total_amount >= 0)`|Total sale amount (sum of child `tickets.unit_price`).|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## 7. `tickets`

Represents individual ride admission tickets issued within a `Sale`.

|Column|Type|Nullable|Constraints / Default|Description|
|---|---|---|---|---|
|`id`|`uuid`|No|`PK`|Unique ticket identifier.|
|`sale_id`|`uuid`|No|`FK -> sales(id)`|Parent sale transaction (determines the ticket's single `Buyer`).|
|`ride_id`|`uuid`|No|`FK -> rides(id)`|Ride that this ticket grants access to.|
|`ticket_code`|`varchar(32)`|No|`UNIQUE` (global)|Cryptographically generated unique ticket code (e.g., `AP-20261129-XXXXXXXX`).|
|`usage_date`|`date`|No|—|Scheduled park calendar date for using the ticket.|
|`usage_time`|`time`|No|—|Scheduled admission time; must fall within an active `ride_schedules` block.|
|`unit_price`|`numeric(10,2)`|No|`CHECK (unit_price >= 0)`|Price snapshot copied from `rides.ticket_price` at purchase time.|
|_(audit columns)_|—|—|See Global Audit Columns|`created_at`, `updated_at`, `created_by`, `updated_by`, `deleted_at`.|

---

## Index Summary (Supporting Business Rules & Reports)

|Table|Index Name|Columns|Purpose|
|---|---|---|---|
|`rides`|`ux_rides_name_active`|`(name)` WHERE `deleted_at IS NULL`|Prevents duplicate active ride names.|
|`ride_schedules`|`ix_ride_schedules_ride_day_time`|`(ride_id, day_of_week, start_time, end_time)`|Fast schedule validation during ticket sales.|
|`employees`|`ux_employees_document_active`|`(document_number)` WHERE `deleted_at IS NULL`|Prevents duplicate employee IDs.|
|`employees`|`ux_employees_email_active`|`(email)` WHERE `deleted_at IS NULL`|Prevents duplicate employee emails.|
|`employees`|`ix_employees_assigned_ride_id`|`(assigned_ride_id)`|Optimizes operator-by-ride listing report.|
|`users`|`ux_users_employee_id_active`|`(employee_id)` WHERE `deleted_at IS NULL`|Enforces 1-to-1 active user per employee.|
|`users`|`ux_users_username_active`|`(username)` WHERE `deleted_at IS NULL`|Fast login lookup and unique usernames.|
|`buyers`|`ux_buyers_document_active`|`(document_number)` WHERE `deleted_at IS NULL`|Prevents duplicate buyer registrations.|
|`sales`|`ix_sales_sale_date`|`(sale_date)`|Optimizes daily and monthly revenue reports.|
|`sales`|`ix_sales_buyer_sale_date`|`(buyer_id, sale_date)`|Optimizes top buyer per month/year report.|
|`tickets`|`ux_tickets_ticket_code`|`(ticket_code)`|Enforces globally unique ticket identification codes.|
|`tickets`|`ix_tickets_ride_usage_date`|`(ride_id, usage_date)`|Optimizes tickets-by-ride and top-selling ride reports.|
|`tickets`|`ix_tickets_usage_date`|`(usage_date)`|Optimizes total tickets sold by date report.|
