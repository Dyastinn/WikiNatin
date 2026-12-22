using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

public class DeleteModel(
    GetSectionHandler getSection, CountInsideHandler countInside, DeleteSectionHandler deleteSection) : PageModel
{
    public SectionDetails Section { get; private set; } = null!;

    // What is deleted together with the section.
    public InsideCount Inside { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var section = await getSection.HandleAsync(new GetSectionQuery(id), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        Section = section;
        Inside = await countInside.HandleAsync(new CountInsideQuery(id), cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var deleted = await deleteSection.HandleAsync(new DeleteSectionCommand(id), cancellationToken);
        if (deleted is null)
        {
            return NotFound();
        }

        this.ShowMessage("Sections.Deleted");
        return deleted.ParentId is null
            ? RedirectToPage("/Spaces/View/View", new { id = deleted.SpaceId })
            : RedirectToPage("/Sections/View/View", new { id = deleted.ParentId });
    }
}
