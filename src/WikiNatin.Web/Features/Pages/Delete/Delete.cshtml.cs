using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

public class DeleteModel(GetPageHandler getPage, DeletePageHandler deletePage) : PageModel
{
    public PageDetails Details { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getPage.HandleAsync(new GetPageQuery(id), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        Details = details;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var deleted = await deletePage.HandleAsync(new DeletePageCommand(id), cancellationToken);
        if (deleted is null)
        {
            return NotFound();
        }

        this.ShowMessage("Pages.Deleted");
        return deleted.SectionId is null
            ? RedirectToPage("/Spaces/View/View", new { id = deleted.SpaceId })
            : RedirectToPage("/Sections/View/View", new { id = deleted.SectionId });
    }
}
