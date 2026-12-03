namespace AetheriaPark.Business.Features.Users;

internal static class UserCredentialRules
{
    public const int MaxUsernameLength = 50;

    public const int MinPasswordLength = 8;

    public const int MaxPasswordLength = 128;

    public static bool HasMinimumLength(string? password) =>
        password is not null && password.Length >= MinPasswordLength;

    public static bool HasMaximumLength(string? password) =>
        password is null || password.Length <= MaxPasswordLength;

    public static bool HasUppercase(string? password) =>
        password is not null && password.Any(char.IsUpper);

    public static bool HasLowercase(string? password) =>
        password is not null && password.Any(char.IsLower);

    public static bool HasDigit(string? password) =>
        password is not null && password.Any(char.IsDigit);

    public static bool HasSpecialCharacter(string? password) =>
        password is not null && password.Any(character => !char.IsLetterOrDigit(character));
}
