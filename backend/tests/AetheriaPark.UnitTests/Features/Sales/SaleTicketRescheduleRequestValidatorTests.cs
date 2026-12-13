using AetheriaPark.Business.Features.Sales;
using FluentValidation.Results;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class SaleTicketRescheduleRequestValidatorTests
{
    private readonly SaleTicketRescheduleRequestValidator _validator = new();

    [Fact]
    public void SaleTicketRescheduleRequestValidator_AcceptsMidnightSlot()
    {
        // Arrange
        SaleTicketRescheduleRequest request = new(
            new DateOnly(2026, 12, 12),
            new TimeOnly(0, 0));

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.True(result.IsValid);
    }

    [Fact]
    public void SaleTicketRescheduleRequestValidator_RejectsMissingDateAndTime()
    {
        // Arrange
        SaleTicketRescheduleRequest request = new(default, null);

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(
            result.Errors,
            failure => failure.ErrorMessage == "La fecha de uso es obligatoria.");
        Assert.Contains(
            result.Errors,
            failure => failure.ErrorMessage == "La hora de uso es obligatoria.");
    }
}
