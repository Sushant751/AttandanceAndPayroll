namespace AttendancePayroll.Application.DTOs;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int PageNumber,
    int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;
}

public sealed record DatabaseStatusDto(
    bool IsConnected,
    string ServerName,
    string DatabaseName,
    string Provider,
    string? ErrorMessage = null);

public sealed record DatabaseInitializationResult(
    bool Succeeded,
    bool RequiresFirstRunSetup,
    string? ErrorMessage = null);
