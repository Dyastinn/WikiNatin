using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

public class EditModel(GetSpaceHandler getSpace, EditSpaceHandler editSpace) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public SpaceForm Form { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var space = await getSpace.HandleAsync(new GetSpaceQuery(Id), cancellationToken);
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
            new EditSpaceCommand(Id, Form.Name!, Form.Description), cancellationToken);

        if (!isSaved)
        {
            return NotFound();
        }

        this.ShowMessage("Spaces.Saved");
        return RedirectToPage("/Spaces/View/View", new { id = Id });
    }
}
