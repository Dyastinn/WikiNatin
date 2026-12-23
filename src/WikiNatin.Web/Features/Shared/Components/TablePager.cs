namespace WikiNatin.Web.Features.Shared;

// What _TablePager.cshtml needs: how many there are, and links to the other pages. Words and the size stay in those links.
// Show is another choice on the page that stays, as ?show=.
public record TablePager(CountedList List, string? Words, string? Show = null)
{
    public string GetLink(int page)
    {
        var link = $"?p={page}&size={TableSize.ToValue(List.Size)}";
        link = Show is null ? link : $"{link}&show={Uri.EscapeDataString(Show)}";
        return string.IsNullOrWhiteSpace(Words) ? link : $"{link}&q={Uri.EscapeDataString(Words)}";
    }

    // The first, the last and those around this one. Null is a gap.
    public IEnumerable<int?> GetPages()
    {
        var before = 0;
        foreach (var page in Enumerable.Range(1, List.PageCount)
            .Where(page => page == 1 || page == List.PageCount || Math.Abs(page - List.Page) <= 1))
        {
            if (page > before + 1)
            {
                yield return null;
            }

            yield return page;
            before = page;
        }
    }
}
