using System.Globalization;
using System.Security.Cryptography;

namespace AetheriaPark.Business.Features.Sales;

public sealed class TicketCodeGenerator : ITicketCodeGenerator
{
    private const int SuffixLength = 8;
    private const string SuffixAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public string Generate(DateOnly parkDate)
    {
        string datePart = parkDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        string suffix = RandomNumberGenerator.GetString(SuffixAlphabet, SuffixLength);
        return $"AP-{datePart}-{suffix}";
    }
}
