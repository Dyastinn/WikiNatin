using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Web.Features.Shared;

// One page of a table that also says how many there are. Counting costs an extra query, so long lists that only need
// Previous and Next use PagedList.
public abstract record CountedList(int Page, int Size, int Total)
{
    public int PageCount => Math.Max(1, (Total + Size - 1) / Size);

    // The place of the first and last one on this page, counted from 1.
    public int First => ((Page - 1) * Size) + 1;

    public int Last => Math.Min(Page * Size, Total);
}

public record CountedList<T>(IReadOnlyList<T> Items, int Page, int Size, int Total) : CountedList(Page, Size, Total);

public static class CountedListQuery
{
    // After the last page comes the last page again, for example when people were removed in the meantime.
    public static async Task<CountedList<T>> ToCountedListAsync<T>(
        this IQueryable<T> query, int page, int size, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var list = new CountedList<T>([], 1, size, total);
        page = Math.Clamp(page, 1, list.PageCount);
        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return list with { Items = items, Page = page };
    }
}
