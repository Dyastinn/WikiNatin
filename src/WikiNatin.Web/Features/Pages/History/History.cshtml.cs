using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

public class HistoryModel(GetPageHandler getPage, ListRevisionsHandler listRevisions) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public PageDetails Current { get; private set; } = null!;

    public PagedList<RevisionSummary> Revisions { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var current = await getPage.HandleAsync(new GetPageQuery(id, User.GetUserId()!.Value), cancellationToken);
        if (current is null)
        {
            return NotFound();
        }

        Current = current;
        Revisions = await listRevisions.HandleAsync(new ListRevisionsQuery(id, PageNumber), cancellationToken);
        return Page();
    }
}
