using System.Diagnostics.CodeAnalysis;
using AetheriaPark.Business.Common;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeService(
    IEmployeeRepository employeeRepository,
    IRideRepository rideRepository)
{
    public async Task<EmployeeResponse> CreateAsync(
        EmployeeRequest request,
        CancellationToken cancellationToken)
    {
        string documentNumber = request.DocumentNumber.Trim();
        string email = NormalizeEmail(request.Email);
        EmployeeRole role = Enum.Parse<EmployeeRole>(request.Role.Trim(), ignoreCase: false);
        List<Ride> assignedRides = await ValidateRideAssignmentsAsync(
            role,
            request.RideIds,
            cancellationToken);
        await ValidateIdentifiersAsync(documentNumber, email, null, cancellationToken);

        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            DocumentNumber = documentNumber,
            Email = email,
            Phone = NormalizePhone(request.Phone),
            Role = role,
        };

        await employeeRepository.AddAsync(employee, cancellationToken);
        foreach (Ride ride in assignedRides)
        {
            EmployeeRide assignment = new()
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employee.Id,
                RideId = ride.Id,
            };
            await employeeRepository.AddRideAssignmentAsync(assignment, cancellationToken);
        }

        await SaveChangesAsync(cancellationToken);

        return ToResponse(employee, assignedRides);
    }

    public async Task<PagedResult<EmployeeResponse>> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        int totalCount = await employeeRepository.CountAsync(cancellationToken);
        List<Employee> employees = await employeeRepository.GetPageAsync(
            PageRequest.GetSkip(page, pageSize),
            pageSize,
            cancellationToken);
        var items = employees
            .Select(employee => ToResponse(
                employee,
                employee.RideAssignments.Select(assignment => assignment.Ride).ToArray()))
            .ToList();
        return new PagedResult<EmployeeResponse>(items, page, pageSize, totalCount);
    }

    public async Task<EmployeeResponse> GetByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        Employee employee = await employeeRepository.FindByIdWithRidesAsync(
            employeeId,
            cancellationToken)
            ?? throw new EmployeeNotFoundException("El empleado no existe.");
        return ToResponse(
            employee,
            employee.RideAssignments.Select(assignment => assignment.Ride).ToArray());
    }

    public async Task<EmployeeResponse> UpdateAsync(
        Guid employeeId,
        Guid? actorEmployeeId,
        EmployeeRequest request,
        CancellationToken cancellationToken)
    {
        Employee employee = await employeeRepository.FindByIdAsync(employeeId, cancellationToken)
            ?? throw new EmployeeNotFoundException("El empleado no existe.");
        string documentNumber = request.DocumentNumber.Trim();
        string email = NormalizeEmail(request.Email);
        EmployeeRole role = Enum.Parse<EmployeeRole>(request.Role.Trim(), ignoreCase: false);
        if (actorEmployeeId == employee.Id
            && employee.Role == EmployeeRole.Admin
            && role == EmployeeRole.RideOperator)
        {
            throw new EmployeeSelfDemotionException(
                "No puedes cambiar tu propio rol de administrador a operador de atracciones.");
        }

        List<Ride> assignedRides = await ValidateRideAssignmentsAsync(
            role,
            request.RideIds,
            cancellationToken);
        await ValidateIdentifiersAsync(documentNumber, email, employee.Id, cancellationToken);

        employee.FirstName = request.FirstName.Trim();
        employee.LastName = request.LastName.Trim();
        employee.DocumentNumber = documentNumber;
        employee.Email = email;
        employee.Phone = NormalizePhone(request.Phone);
        employee.Role = role;

        List<EmployeeRide> activeAssignments =
            await employeeRepository.GetActiveRideAssignmentsAsync(
                employee.Id,
                cancellationToken);
        var requestedRideIds = assignedRides
            .Select(ride => ride.Id)
            .ToHashSet();
        foreach (EmployeeRide assignment in activeAssignments)
        {
            if (!requestedRideIds.Contains(assignment.RideId))
            {
                employeeRepository.RemoveRideAssignment(assignment);
            }
        }

        var activeRideIds = activeAssignments
            .Select(assignment => assignment.RideId)
            .ToHashSet();
        foreach (Ride ride in assignedRides)
        {
            if (!activeRideIds.Contains(ride.Id))
            {
                EmployeeRide assignment = new()
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = employee.Id,
                    RideId = ride.Id,
                };
                await employeeRepository.AddRideAssignmentAsync(
                    assignment,
                    cancellationToken);
            }
        }

        await SaveChangesAsync(cancellationToken);

        return ToResponse(employee, assignedRides);
    }

    public async Task DeleteAsync(
        Guid employeeId,
        Guid? actorEmployeeId,
        CancellationToken cancellationToken)
    {
        Employee employee = await employeeRepository.FindByIdAsync(employeeId, cancellationToken)
            ?? throw new EmployeeNotFoundException("El empleado no existe.");
        if (actorEmployeeId == employee.Id)
        {
            throw new EmployeeSelfRemovalException(
                "No puedes eliminar tu propio registro de empleado.");
        }

        List<EmployeeRide> activeAssignments =
            await employeeRepository.GetActiveRideAssignmentsAsync(
                employee.Id,
                cancellationToken);
        foreach (EmployeeRide assignment in activeAssignments)
        {
            employeeRepository.RemoveRideAssignment(assignment);
        }

        employeeRepository.Remove(employee);
        await employeeRepository.RevokeLinkedUserAsync(employee.Id, cancellationToken);
        await SaveChangesAsync(cancellationToken);
    }

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await employeeRepository.SaveChangesAsync(cancellationToken);
        }
        catch (EmployeeUpdateConflictException exception)
        {
            throw new EmployeeConcurrencyConflictException(
                "El empleado fue modificado por otro usuario. Recarga e intenta nuevamente.",
                exception);
        }
        catch (EmployeeRideUniqueViolationException exception)
        {
            throw new EmployeeRideAssignmentException(
                "La asignación de atracción ya existe.",
                exception);
        }
        catch (EmployeeIdentifierUniqueViolationException exception)
        {
            if (exception.Field == EmployeeUniqueField.Email)
            {
                throw new EmployeeEmailConflictException(
                    "Ya existe un empleado con ese correo electrónico.",
                    exception);
            }

            throw new EmployeeDocumentConflictException(
                "Ya existe un empleado con ese número de documento.",
                exception);
        }
    }

    private async Task<List<Ride>> ValidateRideAssignmentsAsync(
        EmployeeRole role,
        IReadOnlyList<Guid>? rideIds,
        CancellationToken cancellationToken)
    {
        if (role == EmployeeRole.Admin && rideIds is { Count: > 0 })
        {
            throw new EmployeeRideAssignmentException(
                "Un administrador no puede tener atracciones asignadas.");
        }

        List<Ride> rides = [];
        foreach (Guid rideId in (rideIds ?? []).Distinct())
        {
            Ride ride = await rideRepository.FindByIdAsync(rideId, cancellationToken)
                ?? throw new EmployeeRideAssignmentException(
                    "Una o más atracciones seleccionadas no existen o fueron eliminadas.");
            rides.Add(ride);
        }

        return rides;
    }

    private async Task ValidateIdentifiersAsync(
        string documentNumber,
        string email,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken)
    {
        bool documentExists = await employeeRepository.ExistsByDocumentAsync(
            documentNumber,
            excludeEmployeeId,
            cancellationToken);
        if (documentExists)
        {
            throw new EmployeeDocumentConflictException(
                "Ya existe un empleado con ese número de documento.");
        }

        bool emailExists = await employeeRepository.ExistsByEmailAsync(
            email,
            excludeEmployeeId,
            cancellationToken);
        if (emailExists)
        {
            throw new EmployeeEmailConflictException(
                "Ya existe un empleado con ese correo electrónico.");
        }
    }

    [SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "Email addresses are stored lowercase by project convention.")]
    private static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    private static string? NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    private static EmployeeResponse ToResponse(
        Employee employee,
        IReadOnlyList<Ride> assignedRides) =>
        new(
            employee.Id,
            employee.FirstName,
            employee.LastName,
            employee.DocumentNumber,
            employee.Email,
            employee.Phone,
            employee.Role.ToString(),
            assignedRides
                .OrderBy(ride => ride.Name, StringComparer.Ordinal)
                .Select(ride => new EmployeeRideResponse(ride.Id, ride.Name))
                .ToArray());
}
