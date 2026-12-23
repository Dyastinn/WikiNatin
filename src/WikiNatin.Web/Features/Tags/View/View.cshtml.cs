using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Tags;

// The id finds the tag. The slug is only there to be read, as for pages (D6).
public class ViewModel(GetTagHandler getTag, ListTaggedPagesHandler listPages, ListAboveHandler listAbove) : PageModel
{
    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public TagSummary Details { get; private set; } = null!;

    public CountedList<TaggedPage> Pages { get; private set; } = null!;

    // The names of the sections each page is in.
    public ILookup<long, string> Above { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId()!.Value;
        var details = await getTag.HandleAsync(new GetTagQuery(id, userId), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        Details = details;
        Pages = await listPages.HandleAsync(new ListTaggedPagesQuery(id, userId, PageNumber), cancellationToken);
        Above = await listAbove.HandleAsync(new ListAboveQuery([.. Pages.Items.Select(page => page.Id)]), cancellationToken);
        return Page();
    }
}
