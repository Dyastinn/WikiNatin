using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Web.Features.Shared;

// One page of a long list.
public record PagedList<T>(IReadOnlyList<T> Items, int Page, bool HasMore);

public static class PagedList
{
    public const int PageSize = 50;
    private const int LastPage = 10_000;

    public static async Task<PagedList<T>> ToPagedListAsync<T>(
        this IQueryable<T> query, int page, CancellationToken cancellationToken, int size = PageSize)
    {
        page = Math.Clamp(page, 1, LastPage);

        // One extra row tells whether there is a next page.
        var items = await query
            .Skip((page - 1) * size)
            .Take(size + 1)
            .ToListAsync(cancellationToken);

        return new PagedList<T>(items.Take(size).ToList(), page, items.Count > size);
    }
}
