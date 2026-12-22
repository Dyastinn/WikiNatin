using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

// The id finds the space. The slug is only there to be read (D6).
public class ViewModel(GetSpaceHandler getSpace, ListPagesHandler listPages) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public SpaceSummary Space { get; private set; } = null!;

    public PagedList<PageSummary> Pages { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var space = await getSpace.HandleAsync(new GetSpaceQuery(id), cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Space = space;
        Pages = await listPages.HandleAsync(new ListPagesQuery(id, PageNumber), cancellationToken);
        return Page();
    }
}
