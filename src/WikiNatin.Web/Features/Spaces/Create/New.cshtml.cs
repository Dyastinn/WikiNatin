using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

// Only who can create spaces can open this page (Program.cs).
public class NewModel(CreateSpaceHandler createSpace) : PageModel
{
    [BindProperty]
    public SpaceForm Form { get; set; } = new();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var id = await createSpace.HandleAsync(
            new CreateSpaceCommand(Form.Name!, Form.Description, User.GetUserId()!.Value), cancellationToken);
        if (id is null)
        {
            return Forbid();
        }

        this.ShowMessage("Spaces.Created");
        return RedirectToPage("/Spaces/View/View", new { id });
    }
}
