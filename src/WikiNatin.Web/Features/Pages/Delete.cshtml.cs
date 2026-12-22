using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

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
        var spaceId = await deletePage.HandleAsync(new DeletePageCommand(id), cancellationToken);
        return spaceId is null ? NotFound() : RedirectToPage("/Spaces/View", new { id = spaceId });
    }
}
