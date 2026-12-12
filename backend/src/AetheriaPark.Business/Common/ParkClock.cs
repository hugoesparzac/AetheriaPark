using Microsoft.Extensions.Options;

namespace AetheriaPark.Business.Common;

public sealed class ParkClock(TimeProvider timeProvider, IOptions<ParkOptions> options)
{
    private readonly TimeZoneInfo _parkTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public DateTimeOffset Now =>
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _parkTimeZone);

    public string TimeZoneId => _parkTimeZone.Id;

    public DateTimeOffset ToParkInstant(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, _parkTimeZone.GetUtcOffset(local));
    }
}
