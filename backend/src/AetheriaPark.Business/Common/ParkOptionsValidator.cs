using Microsoft.Extensions.Options;

namespace AetheriaPark.Business.Common;

public sealed class ParkOptionsValidator : IValidateOptions<ParkOptions>
{
    public ValidateOptionsResult Validate(string? name, ParkOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.TimeZoneId))
        {
            return ValidateOptionsResult.Fail("Park time zone is not configured.");
        }

        return TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZoneId, out _)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"Park time zone '{options.TimeZoneId}' is invalid.");
    }
}
