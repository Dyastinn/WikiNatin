using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

// The id finds the space. The slug is only there to be read (D6).
public class ViewModel(
    GetSpaceHandler getSpace, ListChildrenHandler listChildren, GetTreeHandler getTree) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public SpaceSummary Space { get; private set; } = null!;

    public PagedList<ChildSummary> Children { get; private set; } = null!;

    public TreeLevel Tree { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var space = await getSpace.HandleAsync(new GetSpaceQuery(id), cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Space = space;
        Children = await listChildren.HandleAsync(new ListChildrenQuery(id, null, PageNumber), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(id, [], null, OpenSections.Read(Request)), cancellationToken);
        return Page();
    }
}
