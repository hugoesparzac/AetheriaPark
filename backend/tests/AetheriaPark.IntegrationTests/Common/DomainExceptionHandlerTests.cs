using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Sales;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace AetheriaPark.IntegrationTests.Common;

public sealed class DomainExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_MapsNewTicketActionExceptions()
    {
        // Arrange
        (Exception Exception, int StatusCode, string Title)[] cases =
        [
            (
                new TicketNotFoundException("El ticket no existe en esta venta."),
                StatusCodes.Status404NotFound,
                "Ticket no encontrado"),
            (
                new TicketActionNotAllowedException("El ticket ya fue utilizado."),
                StatusCodes.Status409Conflict,
                "Acción no permitida"),
            (
                new SaleConcurrencyConflictException("La venta fue modificada por otro usuario."),
                StatusCodes.Status409Conflict,
                "Conflicto de actualización"),
        ];

        foreach ((Exception exception, int statusCode, string title) in cases)
        {
            CapturingProblemDetailsService problemDetailsService = new();
            DomainExceptionHandler handler = new(
                problemDetailsService,
                NullLogger<DomainExceptionHandler>.Instance);
            DefaultHttpContext httpContext = new();

            // Act
            bool handled = await handler.TryHandleAsync(
                httpContext,
                exception,
                CancellationToken.None);

            // Assert
            Assert.True(handled);
            Assert.Equal(statusCode, httpContext.Response.StatusCode);
            Assert.NotNull(problemDetailsService.ProblemDetails);
            Assert.Equal(statusCode, problemDetailsService.ProblemDetails.Status);
            Assert.Equal(title, problemDetailsService.ProblemDetails.Title);
            Assert.Equal(exception.Message, problemDetailsService.ProblemDetails.Detail);
        }
    }

    private sealed class CapturingProblemDetailsService : IProblemDetailsService
    {
        public ProblemDetails? ProblemDetails { get; private set; }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            ProblemDetails = context.ProblemDetails;
            return ValueTask.FromResult(true);
        }

        public ValueTask WriteAsync(ProblemDetailsContext context) =>
            throw new NotSupportedException();
    }
}
