using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

public enum SearchOutcome
{
    // No page was found, each time.
    Nothing,

    // Pages were found, but nobody opened one.
    NotOpened,

    Opened,
}

// Without an outcome, all of them. Filter is a part of the words.
public record ListSearchesQuery(SearchOutcome? Outcome, string? Filter, int Page, int Size);

// The same words, searched one or more times. PageId and PageTitle are the page that was opened most.
public record SearchSummary(string Words, int Times, DateOnly LastOn, SearchOutcome Outcome, long? PageId, string? PageTitle);

public class ListSearchesHandler(WikiDbContext db)
{
    // Only for an Admin, who can view every page. The most searched first.
    public async Task<CountedList<SearchSummary>> HandleAsync(ListSearchesQuery query, CancellationToken cancellationToken)
    {
        var records = db.SearchRecords.AsQueryable();
        foreach (var word in LikePatterns.From(query.Filter))
        {
            records = records.Where(record => EF.Functions.ILike(record.Words, word, LikePatterns.Escape));
        }

        var groups = records
            .GroupBy(record => record.Words)
            .Select(group => new
            {
                Words = group.Key,
                Times = group.Count(),
                LastOn = group.Max(record => record.SearchedOn),
                Found = group.Max(record => record.FoundCount),
                Opened = group.Count(record => record.OpenedPageId != null),
            });
        groups = query.Outcome switch
        {
            SearchOutcome.Nothing => groups.Where(group => group.Found == 0 && group.Opened == 0),
            SearchOutcome.NotOpened => groups.Where(group => group.Found > 0 && group.Opened == 0),
            SearchOutcome.Opened => groups.Where(group => group.Opened > 0),
            _ => groups,
        };
        var found = await groups
            .OrderByDescending(group => group.Times)
            .ThenByDescending(group => group.LastOn)
            .ThenBy(group => group.Words)
            .ToCountedListAsync(query.Page, query.Size, cancellationToken);

        // A deleted page is left out.
        var words = found.Items.Where(group => group.Opened > 0).Select(group => group.Words).ToArray();
        var opened = await db.SearchRecords
            .Where(record => words.Contains(record.Words) && record.OpenedPage != null)
            .GroupBy(record => new { record.Words, record.OpenedPage!.Id, record.OpenedPage.Title })
            .Select(group => new { group.Key.Words, group.Key.Id, group.Key.Title, Times = group.Count() })
            .ToListAsync(cancellationToken);
        var pages = opened
            .GroupBy(page => page.Words)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(page => page.Times).ThenBy(page => page.Id).First());

        return new CountedList<SearchSummary>(
            [.. found.Items.Select(group =>
            {
                var page = pages.GetValueOrDefault(group.Words);
                var outcome = (group.Opened, group.Found) switch
                {
                    ( > 0, _) => SearchOutcome.Opened,
                    (_, > 0) => SearchOutcome.NotOpened,
                    _ => SearchOutcome.Nothing,
                };
                return new SearchSummary(group.Words, group.Times, group.LastOn, outcome, page?.Id, page?.Title);
            })],
            found.Page,
            found.Size,
            found.Total);
    }
}
