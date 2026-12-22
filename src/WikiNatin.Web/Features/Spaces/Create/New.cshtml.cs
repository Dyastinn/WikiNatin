using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Spaces;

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
            new CreateSpaceCommand(Form.Name!, Form.Description), cancellationToken);

        return RedirectToPage("/Spaces/View/View", new { id });
    }
}
