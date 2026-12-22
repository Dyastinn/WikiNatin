using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Spaces;

// The id finds the space. The slug is only there to be read (D6).
public class ViewModel(GetSpaceHandler getSpace) : PageModel
{
    public SpaceSummary Space { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var space = await getSpace.HandleAsync(new GetSpaceQuery(id), cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Space = space;
        return Page();
    }
}
