using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features;

public class IndexModel(DatabaseStatus database, ListSpacesHandler listSpaces) : PageModel
{
    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Null when the database is not ready.
    public PagedList<SpaceSummary>? List { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        if (await database.IsReadyAsync(cancellationToken))
        {
            List = await listSpaces.HandleAsync(new ListSpacesQuery(PageNumber), cancellationToken);
        }
    }
}
