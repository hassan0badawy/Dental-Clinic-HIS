// OWNER: P4 - wrapper lel pagination (items, page, pageSize, total)

namespace DentalClinic.Web.DTOs;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
