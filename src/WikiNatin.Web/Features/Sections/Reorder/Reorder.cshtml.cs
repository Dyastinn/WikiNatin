using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

// Has no page of its own. _ChildrenList.cshtml sends its forms here, and then shows the list again.
public class ReorderModel(ReorderItemHandler reorderItem) : PageModel
{
    // Required, because otherwise a request without it would mean the first one, Up.
    [BindProperty, BindRequired]
    public ReorderTo To { get; set; }

    [BindProperty]
    public long? NeighborId { get; set; }

    // The page of the list to go back to.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        var item = await reorderItem.HandleAsync(new ReorderItemCommand(id, To, User.GetUserId()!.Value, NeighborId), cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        if (item.IsChanged)
        {
            this.ShowMessage("Sections.Reordered");
        }

        int? page = PageNumber > 1 ? PageNumber : null;
        return item.SectionId is null
            ? RedirectToPage("/Spaces/View/View", new { id = item.SpaceId, p = page, arrange = "true" })
            : RedirectToPage("/Sections/View/View", new { id = item.SectionId, p = page, arrange = "true" });
    }
}
