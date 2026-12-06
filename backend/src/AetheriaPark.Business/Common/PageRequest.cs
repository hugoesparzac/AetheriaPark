using System.Collections.Frozen;

namespace AetheriaPark.Business.Common;

public static class PageRequest
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;

    public static IReadOnlySet<int> AllowedPageSizes { get; } = FrozenSet.Create(10, 30, 100);

    public static int GetSkip(int page, int pageSize)
    {
        long skip = ((long)page - 1) * pageSize;
        return skip > int.MaxValue ? int.MaxValue : (int)skip;
    }
}
