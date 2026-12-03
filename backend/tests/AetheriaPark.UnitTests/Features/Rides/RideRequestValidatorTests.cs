using AetheriaPark.Business.Features.Rides;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Rides;

public sealed class RideRequestValidatorTests
{
    private readonly RideRequestValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Validate_BlankName_ReturnsSpanishRequiredError(string name)
    {
        // Arrange
        RideRequest request = new(name, null, 100m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Name)
            .WithErrorMessage("El nombre de la atracción es obligatorio.");
    }

    [Fact]
    public void Validate_NameAboveMaxLength_ReturnsSpanishLengthError()
    {
        // Arrange
        RideRequest request = new(new string('a', 101), null, 100m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Name)
            .WithErrorMessage("El nombre de la atracción es demasiado largo.");
    }

    [Fact]
    public void Validate_NameWithSurroundingWhitespaceAtTrimmedMax_HasNoErrors()
    {
        // Arrange
        RideRequest request = new($"  {new string('a', 100)}  ", null, 100m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_DescriptionAboveMaxLength_ReturnsSpanishLengthError()
    {
        // Arrange
        RideRequest request = new("Montaña Rusa", new string('d', 501), 100m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Description)
            .WithErrorMessage("La descripción es demasiado larga.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ZeroOrNegativePrice_ReturnsSpanishPositivePriceError(decimal price)
    {
        // Arrange
        RideRequest request = new("Montaña Rusa", null, price);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.TicketPrice)
            .WithErrorMessage("El precio debe ser mayor que cero.");
    }

    [Fact]
    public void Validate_PriceWithMoreThanTwoDecimals_ReturnsSpanishFormatError()
    {
        // Arrange
        RideRequest request = new("Montaña Rusa", null, 123.456m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.TicketPrice)
            .WithErrorMessage("El precio debe tener como máximo dos decimales.");
    }

    [Fact]
    public void Validate_PriceAboveMaximum_ReturnsSpanishMaxPriceError()
    {
        // Arrange
        RideRequest request = new("Montaña Rusa", null, 100_000_000m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.TicketPrice)
            .WithErrorMessage("El precio es demasiado alto.");
    }

    [Fact]
    public void Validate_DescriptionWithSurroundingWhitespaceAtTrimmedMax_HasNoErrors()
    {
        // Arrange
        RideRequest request = new(
            "Montaña Rusa",
            $"  {new string('d', 500)}  ",
            100m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_ValidRequestWithNullDescription_HasNoErrors()
    {
        // Arrange
        RideRequest request = new("Montaña Rusa", null, 199.99m);

        // Act
        TestValidationResult<RideRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
