using System.Net.Mail;

namespace AetheriaPark.Business.Common;

internal static class EmailRules
{
    public static bool IsValid(string? email)
    {
        if (email is null)
        {
            return false;
        }

        string trimmedEmail = email.Trim();
        return !trimmedEmail.Any(char.IsWhiteSpace)
            && !trimmedEmail.EndsWith('.')
            && MailAddress.TryCreate(trimmedEmail, out MailAddress? address)
            && string.Equals(address.Address, trimmedEmail, StringComparison.Ordinal)
            && address.Host.Contains('.', StringComparison.Ordinal)
            && !address.Host.StartsWith('[');
    }
}
