namespace AetheriaPark.Business.Common;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public int TotalPages =>
        TotalCount == 0 || PageSize <= 0
            ? 0
            : (TotalCount + PageSize - 1) / PageSize;
}
