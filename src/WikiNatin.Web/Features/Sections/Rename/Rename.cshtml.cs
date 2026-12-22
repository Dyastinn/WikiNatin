using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Sections;

public class RenameModel(GetSectionHandler getSection, RenameSectionHandler renameSection) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public SectionForm Form { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var section = await getSection.HandleAsync(new GetSectionQuery(Id), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        Form = new SectionForm { Name = section.Title };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        return await renameSection.HandleAsync(new RenameSectionCommand(Id, Form.Name!), cancellationToken)
            ? RedirectToPage("/Sections/View/View", new { id = Id })
            : NotFound();
    }
}
