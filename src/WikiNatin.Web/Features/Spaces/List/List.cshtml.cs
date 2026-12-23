using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

public class ListModel(ListSpacesHandler listSpaces) : PageModel
{
    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public PagedList<SpaceCard> Spaces { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Spaces = await listSpaces.HandleAsync(new ListSpacesQuery(User.GetUserId()!.Value, PageNumber), cancellationToken);
}
