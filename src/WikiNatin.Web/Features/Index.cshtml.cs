using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features;

public class IndexModel(DatabaseStatus database, ListSpacesHandler listSpaces) : PageModel
{
    private const int LastPage = 10_000;

    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Null when the database is not reachable.
    public SpaceList? List { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        PageNumber = Math.Clamp(PageNumber, 1, LastPage);

        if (await database.IsReachableAsync(cancellationToken))
        {
            List = await listSpaces.HandleAsync(new ListSpacesQuery(PageNumber), cancellationToken);
        }
    }
}
