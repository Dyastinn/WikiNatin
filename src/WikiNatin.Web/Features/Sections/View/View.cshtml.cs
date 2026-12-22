using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

// The id finds the section. The slug is only there to be read (D6).
public class ViewModel(
    GetSectionHandler getSection,
    GetPathHandler getPath,
    ListChildrenHandler listChildren,
    GetTreeHandler getTree,
    GetPlaceHandler getPlace) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Shows the tools to change the order, as ?arrange=true.
    [BindProperty(SupportsGet = true, Name = "arrange")]
    public bool IsArranging { get; set; }

    public SectionDetails Section { get; private set; } = null!;

    // What the signed-in user can do here. Null when nothing. Doesn't hide the page yet (step 34).
    public PlaceDetails? Place { get; private set; }

    // The sections above this one.
    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public PagedList<ChildSummary> Children { get; private set; } = null!;

    public TreeLevel Tree { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var section = await getSection.HandleAsync(new GetSectionQuery(id), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        Section = section;
        Place = await getPlace.HandleAsync(
            new GetPlaceQuery(User.GetUserId()!.Value, AccessPlace.ForNode(id)), cancellationToken);
        Path = await getPath.HandleAsync(new GetPathQuery(section.ParentId), cancellationToken);
        Children = await listChildren.HandleAsync(
            new ListChildrenQuery(section.SpaceId, id, PageNumber), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(
                section.SpaceId, [.. Path.Select(parent => parent.Id), id], null, OpenSections.Read(Request)), cancellationToken);
        return Page();
    }
}
