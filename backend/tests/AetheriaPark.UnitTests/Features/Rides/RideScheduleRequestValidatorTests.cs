using AetheriaPark.Business.Features.Rides;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Rides;

public sealed class RideScheduleRequestValidatorTests
{
    private readonly RideScheduleRequestValidator _validator = new();

    [Theory]
    [InlineData(10, 0, 10, 0)]
    [InlineData(11, 0, 10, 0)]
    public void Validate_ClosingTimeNotAfterOpening_ReturnsSpanishError(
        int startHour,
        int startMinute,
        int endHour,
        int endMinute)
    {
        // Arrange
        RideScheduleRequest request = new(
            null,
            new TimeOnly(startHour, startMinute),
            new TimeOnly(endHour, endMinute),
            30,
            20);

        // Act
        TestValidationResult<RideScheduleRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.EndTime)
            .WithErrorMessage("La hora de cierre debe ser posterior a la hora de apertura.");
    }
}
