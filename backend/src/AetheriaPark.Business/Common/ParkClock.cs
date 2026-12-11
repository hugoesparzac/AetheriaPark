using Microsoft.Extensions.Options;

namespace AetheriaPark.Business.Common;

public sealed class ParkClock(TimeProvider timeProvider, IOptions<ParkOptions> options)
{
    private readonly TimeZoneInfo _parkTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public DateTimeOffset Now =>
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _parkTimeZone);

    public string TimeZoneId => _parkTimeZone.Id;
}
