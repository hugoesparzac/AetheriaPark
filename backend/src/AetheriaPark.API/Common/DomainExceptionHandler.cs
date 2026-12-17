using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Business.Features.Users;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Common;

public sealed class DomainExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Dictionary<Type, (int StatusCode, string Title)> _errors = new()
    {
        [typeof(BuyerNotFoundException)] = (StatusCodes.Status404NotFound, "Comprador no encontrado"),
        [typeof(BuyerDocumentConflictException)] = (StatusCodes.Status409Conflict, "Documento duplicado"),
        [typeof(BuyerConcurrencyConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de actualización"),
        [typeof(EmployeeNotFoundException)] = (StatusCodes.Status404NotFound, "Empleado no encontrado"),
        [typeof(EmployeeDocumentConflictException)] = (StatusCodes.Status409Conflict, "Documento duplicado"),
        [typeof(EmployeeEmailConflictException)] = (StatusCodes.Status409Conflict, "Correo duplicado"),
        [typeof(EmployeeRideAssignmentException)] = (StatusCodes.Status400BadRequest, "Asignación inválida"),
        [typeof(EmployeeSelfDemotionException)] = (StatusCodes.Status409Conflict, "Cambio de rol no permitido"),
        [typeof(EmployeeSelfRemovalException)] = (StatusCodes.Status409Conflict, "Operación no permitida"),
        [typeof(EmployeeConcurrencyConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de actualización"),
        [typeof(ReportRideNotFoundException)] = (StatusCodes.Status404NotFound, "Atracción no encontrada"),
        [typeof(RideNotFoundException)] = (StatusCodes.Status404NotFound, "Atracción no encontrada"),
        [typeof(RideAccessDeniedException)] = (StatusCodes.Status403Forbidden, "Acceso denegado"),
        [typeof(RideNameConflictException)] = (StatusCodes.Status409Conflict, "Nombre duplicado"),
        [typeof(RideConcurrencyConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de actualización"),
        [typeof(RideScheduleNotFoundException)] = (StatusCodes.Status404NotFound, "Franja no encontrada"),
        [typeof(RideScheduleOverlapException)] = (StatusCodes.Status409Conflict, "Horario superpuesto"),
        [typeof(RideScheduleConcurrencyConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de actualización"),
        [typeof(SaleDateWindowException)] = (StatusCodes.Status400BadRequest, "Fecha fuera de ventana"),
        [typeof(SaleRideUnavailableException)] = (StatusCodes.Status400BadRequest, "Atracción no disponible"),
        [typeof(SaleSlotUnavailableException)] = (StatusCodes.Status409Conflict, "Franja no disponible"),
        [typeof(SaleTicketCountException)] = (StatusCodes.Status400BadRequest, "Cantidad de tickets inválida"),
        [typeof(SaleTicketCodeConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de emisión"),
        [typeof(SaleNotFoundException)] = (StatusCodes.Status404NotFound, "Venta no encontrada"),
        [typeof(TicketNotFoundException)] = (StatusCodes.Status404NotFound, "Ticket no encontrado"),
        [typeof(TicketActionNotAllowedException)] = (StatusCodes.Status409Conflict, "Acción no permitida"),
        [typeof(SaleConcurrencyConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de actualización"),
        [typeof(SaleAccessDeniedException)] = (StatusCodes.Status403Forbidden, "Acceso denegado"),
        [typeof(UserNotFoundException)] = (StatusCodes.Status404NotFound, "Cuenta no encontrada"),
        [typeof(UserEmployeeNotFoundException)] = (StatusCodes.Status400BadRequest, "Empleado inválido"),
        [typeof(UserEmployeeAccountConflictException)] = (StatusCodes.Status409Conflict, "Cuenta duplicada"),
        [typeof(UserUsernameConflictException)] = (StatusCodes.Status409Conflict, "Usuario duplicado"),
        [typeof(UserStatusRequiredException)] = (StatusCodes.Status400BadRequest, "Estado inválido"),
        [typeof(UserSelfDeactivationException)] = (StatusCodes.Status409Conflict, "Operación no permitida"),
        [typeof(UserSelfRemovalException)] = (StatusCodes.Status409Conflict, "Operación no permitida"),
        [typeof(UserConcurrencyConflictException)] = (StatusCodes.Status409Conflict, "Conflicto de actualización"),
    };

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (!_errors.TryGetValue(exception.GetType(), out (int StatusCode, string Title) error))
        {
            return false;
        }

        logger.LogWarning(
            exception,
            "Request rejected with status {StatusCode}: {ExceptionType}",
            error.StatusCode,
            exception.GetType().Name);

        httpContext.Response.StatusCode = error.StatusCode;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = error.StatusCode,
                Title = error.Title,
                Detail = exception.Message,
            },
        });
    }
}
