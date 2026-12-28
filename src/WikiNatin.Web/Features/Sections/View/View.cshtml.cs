using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Shortcuts;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

// The id finds the section. The slug is only there to be read (D6).
public class ViewModel(
    GetSectionHandler getSection,
    GetPathHandler getPath,
    ListChildrenHandler listChildren,
    GetTreeHandler getTree,
    GetPlaceHandler getPlace,
    CanEditSomewhereHandler canEditSomewhere,
    IsFavoriteHandler isFavorite,
    IsPinnedHandler isPinned) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Shows the tools to change the order, as ?arrange=true.
    [BindProperty(SupportsGet = true, Name = "arrange")]
    public bool IsArranging { get; set; }

    public SectionDetails Section { get; private set; } = null!;

    // What the signed-in user can do here.
    public PlaceDetails Place { get; private set; } = null!;

    // If the user has a place to put a copy.
    public bool CanCopy { get; private set; }

    public bool IsFavorite { get; private set; }

    // Only filled in for an Admin, who can change it.
    public bool IsPinned { get; private set; }

    // The sections above this one.
    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public PagedList<ChildSummary> Children { get; private set; } = null!;

    public TreeLevel Tree { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var section = await getSection.HandleAsync(new GetSectionQuery(id, userId), cancellationToken);
        var place = await getPlace.HandleAsync(new GetPlaceQuery(userId, AccessPlace.ForNode(id)), cancellationToken);
        if (section is null || place is null)
        {
            return NotFound();
        }

        Section = section;
        Place = place;
        CanCopy = await canEditSomewhere.HandleAsync(new CanEditSomewhereQuery(userId), cancellationToken);
        IsFavorite = await isFavorite.HandleAsync(new IsFavoriteQuery(userId, id), cancellationToken);
        IsPinned = User.IsAdmin() && await isPinned.HandleAsync(new IsPinnedQuery(id), cancellationToken);
        IsArranging &= place.CanEdit;
        Path = await getPath.HandleAsync(new GetPathQuery(section.ParentId, userId), cancellationToken);
        Children = await listChildren.HandleAsync(
            new ListChildrenQuery(section.SpaceId, id, userId, PageNumber), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(
                section.SpaceId, userId, [.. Path.Select(parent => parent.Id), id], null, OpenSections.Read(Request)), cancellationToken);
        return Page();
    }
}
