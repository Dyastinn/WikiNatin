using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

public class DeleteModel(GetSpaceHandler getSpace, DeleteSpaceHandler deleteSpace) : PageModel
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

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!await deleteSpace.HandleAsync(new DeleteSpaceCommand(id), cancellationToken))
        {
            return NotFound();
        }

        this.ShowMessage("Spaces.Deleted");
        return RedirectToPage("/Index");
    }
}
