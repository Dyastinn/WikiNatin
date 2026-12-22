using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

public class EditModel(
    RequireAccessHandler requireAccess, GetSpaceHandler getSpace, EditSpaceHandler editSpace) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public SpaceForm Form { get; set; } = new();

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForSpace(Id), AccessLevel.Edit), cancellationToken);
        var space = await getSpace.HandleAsync(new GetSpaceQuery(Id, UserId), cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Form = new SpaceForm { Name = space.Name, Description = space.Description };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var isSaved = await editSpace.HandleAsync(
            new EditSpaceCommand(Id, Form.Name!, Form.Description, UserId), cancellationToken);

        if (!isSaved)
        {
            return NotFound();
        }

        this.ShowMessage("Spaces.Saved");
        return RedirectToPage("/Spaces/View/View", new { id = Id });
    }
}
