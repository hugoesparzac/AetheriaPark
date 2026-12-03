# UML Class Diagram — AetheriaPark

Domain model representing the core entities, auditing base class, role enumeration, and cardinalities in `AetheriaPark.Data`.

```mermaid
classDiagram
    class AuditableEntity {
        <<abstract>>
        +Guid Id
        +DateTimeOffset CreatedAt
        +DateTimeOffset? UpdatedAt
        +Guid? CreatedBy
        +Guid? UpdatedBy
        +DateTimeOffset? DeletedAt
    }

    class EmployeeRole {
        <<enumeration>>
        Admin
        RideOperator
    }

    class Ride {
        +string Name
        +string? Description
        +decimal TicketPrice
        +bool IsActive
    }

    class RideSchedule {
        +Guid RideId
        +short? DayOfWeek
        +TimeOnly StartTime
        +TimeOnly EndTime
        +int SlotDurationMinutes
        +int SlotCapacity
    }

    class Employee {
        +string FirstName
        +string LastName
        +string DocumentNumber
        +string Email
        +string? Phone
        +EmployeeRole Role
    }

    class EmployeeRide {
        +Guid EmployeeId
        +Guid RideId
    }

    class User {
        +Guid EmployeeId
        +string Username
        +string PasswordHash
        +bool IsActive
        +DateTimeOffset? LastLoginAt
    }

    class Buyer {
        +string FirstName
        +string LastName
        +string DocumentNumber
        +string? Email
        +string? Phone
    }

    class Sale {
        +Guid BuyerId
        +Guid EmployeeId
        +DateTimeOffset SaleDate
        +decimal TotalAmount
    }

    class Ticket {
        +Guid SaleId
        +Guid RideId
        +string TicketCode
        +DateOnly UsageDate
        +TimeOnly UsageTime
        +decimal UnitPrice
        +short RescheduleCount
        +DateTimeOffset? CheckedInAt
        +Guid? CheckedInByEmployeeId
    }

    AuditableEntity <|-- Ride
    AuditableEntity <|-- RideSchedule
    AuditableEntity <|-- Employee
    AuditableEntity <|-- EmployeeRide
    AuditableEntity <|-- User
    AuditableEntity <|-- Buyer
    AuditableEntity <|-- Sale
    AuditableEntity <|-- Ticket

    Employee --> EmployeeRole
    Employee "1" -- "0..1" User : owns account
    Employee "0..*" -- "0..*" Ride : assigned via EmployeeRide
    Employee "1" -- "0..*" EmployeeRide
    Ride "1" -- "0..*" EmployeeRide
    Ride "1" *-- "0..*" RideSchedule : defines slots
    Buyer "1" -- "0..*" Sale : purchases
    Employee "1" -- "0..*" Sale : registers
    Sale "1" *-- "1..*" Ticket : contains
    Ride "1" -- "0..*" Ticket : admits to
    Employee "0..1" -- "0..*" Ticket : checks in
```

## Key Relationship Notes

- **`Employee` ↔ `User` (`1` to `0..1`):** Administrative staff can register an employee first and assign a login account later. Every `User` maps to exactly one `Employee`, an employee has at most one active account, usernames are unique ignoring case, and removing an account frees the username and employee for a replacement without deleting the employee.
- **`Employee` ↔ `Ride` via `EmployeeRide` (`0..*` to `0..*`):** Each `RideOperator` can be assigned to one or more rides (or temporarily none before assignment), and each `Ride` can have one or more assigned `RideOperator` employees. `Admin` employees never have `EmployeeRide` assignments.
- **`Ride` ◆— `RideSchedule` (`1` to `0..*`):** Operating time windows belong exclusively to a ride (`0..*` upon ride creation by an `Admin` before a `RideOperator` configures schedules; rides require active schedules before selling tickets). `DayOfWeek = null` represents a daily schedule, and each block defines `SlotDurationMinutes` and `SlotCapacity`.
- **`Sale` ◆— `Ticket` (`1` to `1..*`):** A sale groups one or more tickets purchased in a single transaction by one `Buyer` and registered by one `RideOperator` for their assigned active rides. Each `Ticket` tracks single-time rescheduling (`RescheduleCount <= 1`) and ride entry validation (`CheckedInAt`, `CheckedInByEmployeeId`).
- **`AuditableEntity`:** Base class populated automatically by an EF Core `SaveChangesInterceptor` (UTC timestamps, actor user IDs, and soft-delete marker). Optimistic concurrency is handled transparently via PostgreSQL's `xmin` system column.
