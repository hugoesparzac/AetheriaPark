using System.Diagnostics.CodeAnalysis;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeService(
    IEmployeeRepository employeeRepository,
    IRideRepository rideRepository)
{
    [SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "Email addresses are stored lowercase by project convention.")]
    public async Task<EmployeeResponse> CreateAsync(
        EmployeeRequest request,
        CancellationToken cancellationToken)
    {
        string documentNumber = request.DocumentNumber.Trim();
        string email = request.Email.Trim().ToLowerInvariant();
        EmployeeRole role = Enum.Parse<EmployeeRole>(request.Role.Trim(), ignoreCase: false);
        if (role == EmployeeRole.Admin && request.RideIds is { Count: > 0 })
        {
            throw new EmployeeRideAssignmentException(
                "Un administrador no puede tener atracciones asignadas.");
        }

        IReadOnlyList<Guid> rideIds = request.RideIds ?? [];
        foreach (Guid rideId in rideIds)
        {
            if (await rideRepository.FindByIdAsync(rideId, cancellationToken) is null)
            {
                throw new EmployeeRideAssignmentException(
                    "Una o más atracciones seleccionadas no existen o fueron eliminadas.");
            }
        }

        bool documentExists = await employeeRepository.ExistsByDocumentAsync(
            documentNumber,
            null,
            cancellationToken);
        if (documentExists)
        {
            throw new EmployeeDocumentConflictException(
                "Ya existe un empleado con ese número de documento.");
        }

        bool emailExists = await employeeRepository.ExistsByEmailAsync(
            email,
            null,
            cancellationToken);
        if (emailExists)
        {
            throw new EmployeeEmailConflictException(
                "Ya existe un empleado con ese correo electrónico.");
        }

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
        await employeeRepository.SaveChangesAsync(cancellationToken);

        return ToResponse(employee);
    }

    private static string? NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    private static EmployeeResponse ToResponse(Employee employee) =>
        new(
            employee.Id,
            employee.FirstName,
            employee.LastName,
            employee.DocumentNumber,
            employee.Email,
            employee.Phone,
            employee.Role.ToString(),
            []);
}
