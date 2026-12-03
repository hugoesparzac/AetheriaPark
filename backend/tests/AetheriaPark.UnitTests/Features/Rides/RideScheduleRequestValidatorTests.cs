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

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void Validate_WeekdayOutsideZeroToSix_ReturnsSpanishError(int dayOfWeek)
    {
        // Arrange
        RideScheduleRequest request = new(
            (short)dayOfWeek,
            new TimeOnly(10, 0),
            new TimeOnly(12, 0),
            30,
            20);

        // Act
        TestValidationResult<RideScheduleRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.DayOfWeek)
            .WithErrorMessage(
                "El día de la semana debe estar entre domingo (0) y sábado (6).");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void Validate_NonPositiveSlotDuration_ReturnsSpanishError(int slotDurationMinutes)
    {
        // Arrange
        RideScheduleRequest request = new(
            null,
            new TimeOnly(10, 0),
            new TimeOnly(12, 0),
            slotDurationMinutes,
            20);

        // Act
        TestValidationResult<RideScheduleRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.SlotDurationMinutes)
            .WithErrorMessage("La duración de la franja debe ser mayor que cero.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_NonPositiveSlotCapacity_ReturnsSpanishError(int slotCapacity)
    {
        // Arrange
        RideScheduleRequest request = new(
            null,
            new TimeOnly(10, 0),
            new TimeOnly(12, 0),
            30,
            slotCapacity);

        // Act
        TestValidationResult<RideScheduleRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.SlotCapacity)
            .WithErrorMessage("La capacidad por franja debe ser mayor que cero.");
    }

    [Theory]
    [InlineData(10, 0, 10, 15, 30)]
    [InlineData(10, 0, 11, 15, 30)]
    [InlineData(10, 0, 12, 10, 60)]
    public void Validate_WindowNotExactMultipleOfSlotDuration_ReturnsSpanishError(
        int startHour,
        int startMinute,
        int endHour,
        int endMinute,
        int slotDurationMinutes)
    {
        // Arrange
        RideScheduleRequest request = new(
            null,
            new TimeOnly(startHour, startMinute),
            new TimeOnly(endHour, endMinute),
            slotDurationMinutes,
            20);

        // Act
        TestValidationResult<RideScheduleRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.EndTime)
            .WithErrorMessage(
                "La duración de la ventana debe ser al menos una franja "
                + "y múltiplo exacto de la duración de la franja.");
    }

    [Theory]
    [InlineData(10, 0, 11, 0, 30)]
    [InlineData(10, 0, 12, 0, 60)]
    public void Validate_WindowExactMultipleOfSlotDuration_HasNoErrors(
        int startHour,
        int startMinute,
        int endHour,
        int endMinute,
        int slotDurationMinutes)
    {
        // Arrange
        RideScheduleRequest request = new(
            null,
            new TimeOnly(startHour, startMinute),
            new TimeOnly(endHour, endMinute),
            slotDurationMinutes,
            20);

        // Act
        TestValidationResult<RideScheduleRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
