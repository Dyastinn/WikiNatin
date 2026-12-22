using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Search;

// The search box is in the top bar, on every page (_Layout.cshtml).
public class ResultsModel(GetSearchPlaceHandler getPlace, SearchPagesHandler searchPages) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Only the pages of this space. Without it, all spaces.
    [BindProperty(SupportsGet = true, Name = "space")]
    public long? SpaceId { get; set; }

    public SearchPlace? Place { get; private set; }

    // Null when nothing was typed.
    public CountedList<SearchResult>? Results { get; private set; }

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
            Results = await searchPages.HandleAsync(
                new SearchPagesQuery(userId, Words, PageNumber, SpaceId), cancellationToken);
        }

        return Page();
    }
}
