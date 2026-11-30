# UML Class Diagram — AetheriaPark

Domain model representing the core entities, auditing base class, role enumeration, and cardinalities in `AetheriaPark.Data`.

## Key Relationship Notes

- **`Employee` ↔ `User` (`1` to `0..1`):** Administrative staff can register an employee first and assign a login account later. Every `User` maps to exactly one `Employee`.
- **`Ride` ↔ `Employee` (`0..1` to `0..*`):** A ride can have multiple operators (`RideOperator`). Administrative employees always have `AssignedRideId = null`.
- **`Ride` ◆— `RideSchedule` (`1` to `1..*`):** Operating time windows belong exclusively to a ride. `DayOfWeek = null` represents a daily schedule.
- **`Sale` ◆— `Ticket` (`1` to `1..*`):** A sale groups one or more tickets purchased in a single transaction by one `Buyer` and registered by one `RideOperator`.
- **`AuditableEntity`:** Base class populated automatically by an EF Core `SaveChangesInterceptor` (UTC timestamps, actor user IDs, and soft-delete marker). Optimistic concurrency is handled transparently via PostgreSQL's `xmin` system column.
