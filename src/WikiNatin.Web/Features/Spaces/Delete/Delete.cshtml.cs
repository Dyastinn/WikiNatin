using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

public class DeleteModel(
    RequireAccessHandler requireAccess,
    GetSpaceHandler getSpace,
    CountInsideHandler countInside,
    DeleteSpaceHandler deleteSpace) : PageModel
{
    public SpaceSummary Space { get; private set; } = null!;

    // What is deleted together with the space.
    public InsideCount Inside { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForSpace(id), AccessLevel.Manage), cancellationToken);
        var space = await getSpace.HandleAsync(new GetSpaceQuery(id, UserId), cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Space = space;
        Inside = await countInside.HandleAsync(new CountInsideQuery(id, null, UserId), cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!await deleteSpace.HandleAsync(new DeleteSpaceCommand(id, UserId), cancellationToken))
        {
            return NotFound();
        }

        this.ShowMessage("Spaces.Deleted");
        return RedirectToPage("/Spaces/List/List");
    }
}
