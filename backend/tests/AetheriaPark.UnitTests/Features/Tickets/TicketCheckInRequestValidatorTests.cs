using AetheriaPark.Business.Features.Tickets;
using FluentValidation.Results;

namespace AetheriaPark.UnitTests.Features.Tickets;

public sealed class TicketCheckInRequestValidatorTests
{
    private readonly TicketCheckInRequestValidator _validator = new();

    [Fact]
    public void TicketCheckInRequestValidator_AcceptsPaddedThirtyTwoCharacterCode()
    {
        // Arrange
        TicketCheckInRequest request = new(
            Guid.CreateVersion7(),
            $"  {new string('A', 32)}  ");

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        Assert.True(result.IsValid);
    }

    [Fact]
    public void TicketCheckInRequestValidator_RejectsMissingRideBlankCodeAndOverlongCode()
    {
        // Arrange
        TicketCheckInRequest missingRide = new(Guid.Empty, "AP-20261212-AAAAAAAA");
        TicketCheckInRequest blankCode =
            new(Guid.CreateVersion7(), "   ");
        TicketCheckInRequest overlongCode =
            new(Guid.CreateVersion7(), new string('A', 33));

        // Act
        ValidationResult missingRideResult = _validator.Validate(missingRide);
        ValidationResult blankCodeResult = _validator.Validate(blankCode);
        ValidationResult overlongCodeResult = _validator.Validate(overlongCode);

        // Assert
        Assert.Contains(
            missingRideResult.Errors,
            failure => failure.ErrorMessage == "Selecciona una atracción.");
        Assert.Contains(
            blankCodeResult.Errors,
            failure => failure.ErrorMessage == "Ingresa el código del ticket.");
        Assert.Contains(
            overlongCodeResult.Errors,
            failure => failure.ErrorMessage
                == "El código del ticket no debe superar 32 caracteres.");
    }
}
