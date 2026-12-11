namespace AetheriaPark.Data.Common;

internal static class LikePattern
{
    public static string Contains(string value) => $"%{Escape(value.Trim())}%";

    public static string Exact(string value) => Escape(value.Trim());

    private static string Escape(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
