using AetheriaPark.Business.Common;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Common;

public sealed class ParkOptionsValidatorTests
{
    private readonly ParkOptionsValidator _validator = new();

    [Fact]
    public void ParkOptionsValidator_AcceptsConfiguredTimeZone()
    {
        // Arrange
        ParkOptions options = new() { TimeZoneId = "America/Mexico_City" };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Not/AZone")]
    public void ParkOptionsValidator_RejectsBlankOrInvalidTimeZone(string timeZoneId)
    {
        // Arrange
        ParkOptions options = new() { TimeZoneId = timeZoneId };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        Assert.True(result.Failed);
    }
}
