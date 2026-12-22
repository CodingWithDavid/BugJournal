namespace BugJournal.Core.Common.Models;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}

public sealed record ServiceResult<T>(
    bool Succeeded,
    T? Data,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)
{
    public static ServiceResult<T> Ok(T data, IReadOnlyList<string>? warnings = null) =>
        new(true, data, Array.Empty<string>(), warnings ?? Array.Empty<string>());

    public static ServiceResult<T> Fail(params string[] errors) =>
        new(false, default, errors, Array.Empty<string>());

    public static ServiceResult<T> Fail(IReadOnlyList<string> errors) =>
        new(false, default, errors, Array.Empty<string>());
}
