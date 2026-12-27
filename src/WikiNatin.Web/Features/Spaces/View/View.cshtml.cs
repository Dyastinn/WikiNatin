using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

// The id finds the space. The slug is only there to be read (D6).
public class ViewModel(
    GetSpaceHandler getSpace, ListChildrenHandler listChildren, GetTreeHandler getTree, GetPlaceHandler getPlace) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Shows the tools to change the order, as ?arrange=true.
    [BindProperty(SupportsGet = true, Name = "arrange")]
    public bool IsArranging { get; set; }

    public SpaceSummary Space { get; private set; } = null!;

    // What the signed-in user can do here.
    public PlaceDetails Place { get; private set; } = null!;

    public PagedList<ChildSummary> Children { get; private set; } = null!;

    public TreeLevel Tree { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var space = await getSpace.HandleAsync(new GetSpaceQuery(id, userId), cancellationToken);
        var place = await getPlace.HandleAsync(new GetPlaceQuery(userId, AccessPlace.ForSpace(id)), cancellationToken);
        if (space is null || place is null)
        {
            return NotFound();
        }

        Space = space;
        Place = place;
        IsArranging &= place.CanEdit;
        Children = await listChildren.HandleAsync(new ListChildrenQuery(id, null, userId, PageNumber), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(id, userId, [], null, OpenSections.Read(Request)), cancellationToken);
        return Page();
    }
}
