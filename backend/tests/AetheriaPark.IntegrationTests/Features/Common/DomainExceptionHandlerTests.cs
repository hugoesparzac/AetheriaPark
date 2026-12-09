using System.Text.Json;
using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Business.Features.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AetheriaPark.IntegrationTests.Features.Common;

public sealed class DomainExceptionHandlerTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);
    [Fact]
    public async Task TryHandleAsync_MapsDomainException_ToProblemDetails()
    {
        // Arrange
        ServiceProvider services = new ServiceCollection()
            .AddProblemDetails()
            .AddOptions()
            .BuildServiceProvider();
        DomainExceptionHandler handler = new(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);
        DefaultHttpContext httpContext = new()
        {
            RequestServices = services,
        };
        httpContext.Response.Body = new MemoryStream();
        BuyerConcurrencyConflictException exception = new(
            "El comprador fue modificado por otro usuario. Recarga e intenta nuevamente.");

        // Act
        bool handled = await handler.TryHandleAsync(
            httpContext,
            exception,
            CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, httpContext.Response.StatusCode);
        Assert.StartsWith(
            "application/problem+json",
            httpContext.Response.ContentType,
            StringComparison.Ordinal);
        httpContext.Response.Body.Position = 0;
        ProblemDetails? problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            _jsonOptions);
        Assert.NotNull(problem);
        Assert.Equal("Conflicto de actualización", problem.Title);
        Assert.Equal(exception.Message, problem.Detail);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    [Fact]
    public async Task TryHandleAsync_MapsUserStatusRequiredException_ToBadRequest()
    {
        // Arrange
        ServiceProvider services = new ServiceCollection()
            .AddProblemDetails()
            .AddOptions()
            .BuildServiceProvider();
        DomainExceptionHandler handler = new(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);
        DefaultHttpContext httpContext = new()
        {
            RequestServices = services,
        };
        httpContext.Response.Body = new MemoryStream();
        UserStatusRequiredException exception = new(
            "El estado de la cuenta es obligatorio.");

        // Act
        bool handled = await handler.TryHandleAsync(
            httpContext,
            exception,
            CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        ProblemDetails? problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            _jsonOptions);
        Assert.NotNull(problem);
        Assert.Equal("Estado inválido", problem.Title);
        Assert.Equal(exception.Message, problem.Detail);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public async Task TryHandleAsync_MapsSaleTicketCountException_ToBadRequest()
    {
        // Arrange
        ServiceProvider services = new ServiceCollection()
            .AddProblemDetails()
            .AddOptions()
            .BuildServiceProvider();
        DomainExceptionHandler handler = new(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);
        DefaultHttpContext httpContext = new()
        {
            RequestServices = services,
        };
        httpContext.Response.Body = new MemoryStream();
        SaleTicketCountException exception = new(
            "La venta debe incluir entre 1 y 50 tickets.");

        // Act
        bool handled = await handler.TryHandleAsync(
            httpContext,
            exception,
            CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        ProblemDetails? problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            _jsonOptions);
        Assert.NotNull(problem);
        Assert.Equal("Cantidad de tickets inválida", problem.Title);
        Assert.Equal(exception.Message, problem.Detail);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public async Task TryHandleAsync_MapsSaleTicketCodeConflictException_ToConflict()
    {
        // Arrange
        ServiceProvider services = new ServiceCollection()
            .AddProblemDetails()
            .AddOptions()
            .BuildServiceProvider();
        DomainExceptionHandler handler = new(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);
        DefaultHttpContext httpContext = new()
        {
            RequestServices = services,
        };
        httpContext.Response.Body = new MemoryStream();
        SaleTicketCodeConflictException exception = new(
            "No se pudo emitir los tickets por un conflicto de códigos. Intenta nuevamente.");

        // Act
        bool handled = await handler.TryHandleAsync(
            httpContext,
            exception,
            CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        ProblemDetails? problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            _jsonOptions);
        Assert.NotNull(problem);
        Assert.Equal("Conflicto de emisión", problem.Title);
        Assert.Equal(exception.Message, problem.Detail);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    [Fact]
    public async Task TryHandleAsync_UnknownException_ReturnsFalse()
    {
        // Arrange
        ServiceProvider services = new ServiceCollection()
            .AddProblemDetails()
            .AddOptions()
            .BuildServiceProvider();
        DomainExceptionHandler handler = new(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);
        DefaultHttpContext httpContext = new()
        {
            RequestServices = services,
        };
        httpContext.Response.StatusCode = StatusCodes.Status418ImATeapot;
        httpContext.Response.Body = new MemoryStream();

        // Act
        bool handled = await handler.TryHandleAsync(
            httpContext,
            new InvalidOperationException("Unexpected failure."),
            CancellationToken.None);

        // Assert
        Assert.False(handled);
        Assert.Equal(StatusCodes.Status418ImATeapot, httpContext.Response.StatusCode);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }
}
