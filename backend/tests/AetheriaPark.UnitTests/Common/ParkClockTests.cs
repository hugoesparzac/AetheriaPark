using AetheriaPark.Business.Common;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Common;

public sealed class ParkClockTests
{
    [Fact]
    public void ParkClock_UsesConfiguredParkTimeZone()
    {
        // Arrange
        FixedTimeProvider timeProvider = new(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));
        ParkClock parkClock = new(
            timeProvider,
            Options.Create(new ParkOptions { TimeZoneId = "Asia/Tokyo" }));

        // Act
        DateTimeOffset now = parkClock.Now;

        // Assert
        Assert.Equal(TimeSpan.FromHours(9), now.Offset);
        Assert.Equal(new DateTime(2026, 12, 8, 12, 30, 0), now.DateTime);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
