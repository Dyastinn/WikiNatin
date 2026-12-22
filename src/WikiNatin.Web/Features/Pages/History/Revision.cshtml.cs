using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

// One old version of a page, with a button to bring it back.
public class RevisionModel(GetPageHandler getPage, RestoreRevisionHandler restoreRevision) : PageModel
{
    // Sent back with the form, to notice when someone saved the page in the meantime.
    [BindProperty]
    public int NewestNumber { get; set; }

    public PageDetails Old { get; private set; } = null!;

    public bool HasConflict { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, int number, CancellationToken cancellationToken)
    {
        var old = await getPage.HandleAsync(new GetPageQuery(id, number), cancellationToken);
        var newest = await getPage.HandleAsync(new GetPageQuery(id), cancellationToken);
        if (old is null || newest is null)
        {
            return NotFound();
        }

        if (old.RevisionNumber == newest.RevisionNumber)
        {
            return RedirectToPage("/Pages/View/View", new { id });
        }

        Old = old;
        NewestNumber = newest.RevisionNumber;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, int number, CancellationToken cancellationToken)
    {
        var result = await restoreRevision.HandleAsync(
            new RestoreRevisionCommand(id, number, NewestNumber, User.GetUserId()), cancellationToken);

        switch (result)
        {
            case EditPageResult.Saved:
                this.ShowMessage("Pages.Restored");
                return RedirectToPage("/Pages/View/View", new { id });
            case EditPageResult.Conflict:
                HasConflict = true;
                ModelState.Clear(); // Otherwise the form shows the old number again.
                return await OnGetAsync(id, number, cancellationToken);
            default:
                return NotFound();
        }
    }
}
