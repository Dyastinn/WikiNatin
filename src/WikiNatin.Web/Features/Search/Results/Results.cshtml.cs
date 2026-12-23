using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Search;

// The search box is in the top bar, on every page (_Layout.cshtml).
public class ResultsModel(
    GetSearchPlaceHandler getPlace, SearchPagesHandler searchPages, RecordSearchHandler recordSearch) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Only the pages of this space. Without it, all spaces.
    [BindProperty(SupportsGet = true, Name = "space")]
    public long? SpaceId { get; set; }

    // The recorded search, as ?search=. The next page of the results has it already, so it isn't counted again.
    [BindProperty(SupportsGet = true, Name = "search")]
    public Guid? SearchId { get; set; }

    public SearchPlace? Place { get; private set; }

    // Null when nothing was typed.
    public CountedList<SearchResult>? Results { get; private set; }

    // False when no page has all the words, and the results have most of them.
    public bool HasAllWords { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId()!.Value;
        if (SpaceId is not null)
        {
            Place = await getPlace.HandleAsync(new GetSearchPlaceQuery(userId, SpaceId.Value), cancellationToken);
            if (Place is null)
            {
                return NotFound();
            }
        }

        if (!string.IsNullOrWhiteSpace(Words))
        {
            (Results, HasAllWords) = await searchPages.HandleAsync(
                new SearchPagesQuery(userId, Words, PageNumber, SpaceId), cancellationToken);

            // Without a page that has all the words, one may be missing. An Admin sees that in the record.
            var found = HasAllWords ? Results.Total : 0;
            SearchId ??= await recordSearch.HandleAsync(new RecordSearchCommand(Words, found), cancellationToken);
        }

        return Page();
    }
}
