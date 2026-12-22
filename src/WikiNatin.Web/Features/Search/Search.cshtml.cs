using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Search;

// The search box is in the top bar, on every page (_Layout.cshtml).
public class SearchModel(SearchPagesHandler searchPages) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Null when nothing was typed.
    public CountedList<SearchResult>? Results { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(Words))
        {
            Results = await searchPages.HandleAsync(
                new SearchPagesQuery(User.GetUserId()!.Value, Words, PageNumber), cancellationToken);
        }
    }
}
