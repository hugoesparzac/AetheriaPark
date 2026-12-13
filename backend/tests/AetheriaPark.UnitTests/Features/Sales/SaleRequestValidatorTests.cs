using AetheriaPark.Business.Features.Sales;
using FluentValidation.Results;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class SaleRequestValidatorTests
{
    private readonly SaleRequestValidator _validator = new();

    [Fact]
    public void SaleRequestValidator_AcceptsValidRequest()
    {
        // Arrange
        SaleRequest request = new(
            Guid.CreateVersion7(),
            [new SaleTicketRequest(
                Guid.CreateVersion7(),
                new DateOnly(2026, 12, 8),
                new TimeOnly(10, 0))]);

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.True(result.IsValid);
    }

    [Fact]
    public void SaleRequestValidator_RejectsEmptyTickets()
    {
        // Arrange
        SaleRequest request = new(Guid.CreateVersion7(), []);

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        ValidationFailure failure = Assert.Single(result.Errors);
        Assert.Equal(nameof(SaleRequest.Tickets), failure.PropertyName);
        Assert.Equal("La venta debe incluir al menos un ticket.", failure.ErrorMessage);
    }

    [Fact]
    public void SaleRequestValidator_RejectsNullTickets()
    {
        // Arrange
        SaleRequest request = new(Guid.CreateVersion7(), null!);

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        ValidationFailure failure = Assert.Single(result.Errors);
        Assert.Equal(nameof(SaleRequest.Tickets), failure.PropertyName);
        Assert.Equal("La venta debe incluir al menos un ticket.", failure.ErrorMessage);
    }

    [Fact]
    public void SaleRequestValidator_RejectsMoreThanMaximumTickets()
    {
        // Arrange
        SaleTicketRequest ticket = new(
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 8),
            new TimeOnly(10, 0));
        SaleRequest request = new(
            Guid.CreateVersion7(),
            Enumerable
                .Range(0, SaleRequestValidator.MaxTicketsPerSale + 1)
                .Select(_ => ticket)
                .ToList());

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == nameof(SaleRequest.Tickets)
                && failure.ErrorMessage
                    == $"La venta no debe superar {SaleRequestValidator.MaxTicketsPerSale} tickets.");
    }

    [Fact]
    public void SaleRequestValidator_RejectsNullTicketItem()
    {
        // Arrange
        SaleRequest request = new(Guid.CreateVersion7(), [null!]);

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == "Tickets[0]"
                && failure.ErrorMessage == "Cada ticket debe incluir sus datos.");
    }

    [Fact]
    public void SaleRequestValidator_RejectsEmptyRideId()
    {
        // Arrange
        SaleRequest request = new(
            Guid.CreateVersion7(),
            [new SaleTicketRequest(
                Guid.Empty,
                new DateOnly(2026, 12, 8),
                new TimeOnly(10, 0))]);

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.Contains(
            result.Errors,
            failure => failure.PropertyName == "Tickets[0].RideId"
                && failure.ErrorMessage == "La atracción del ticket es obligatoria.");
    }
}
