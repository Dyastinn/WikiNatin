using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

// Shows one level of the space at a time, so it also works in a space with thousands of sections.
// tree-drop.js sends the same form after dragging something to the sidebar.
public class MoveModel(
    RequireAccessHandler requireAccess,
    GetPlaceHandler getPlace,
    GetItemHandler getItem,
    CheckPlaceHandler checkPlace,
    GetPathHandler getPath,
    ListPlacesHandler listPlaces,
    MoveItemHandler moveItem) : PageModel
{
    // The section that is open, as ?to=5. Without it, the top level of the space.
    [BindProperty(SupportsGet = true, Name = "to")]
    public long? PlaceId { get; set; }

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public ItemDetails Item { get; private set; } = null!;

    // The open section and those above it.
    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public PagedList<PathSection> Places { get; private set; } = null!;

    // Needs manage on the open section or space too, because a move can widen who sees the item (D3).
    public bool CanMoveHere { get; private set; }

    // Where the item is now, or home when the user can't open that.
    public string BackUrl { get; private set; } = null!;

    // Someone else deleted or moved the section in the meantime.
    public bool IsPlaceGone { get; private set; }

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        // Otherwise a wrong ?to= would silently mean the top level.
        if (!ModelState.IsValid)
        {
            return NotFound();
        }

        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Manage), cancellationToken);
        var item = await getItem.HandleAsync(new GetItemQuery(id, UserId), cancellationToken);
        if (item is null
            || !await checkPlace.HandleAsync(new CheckPlaceQuery(item.SpaceId, PlaceId), cancellationToken))
        {
            return NotFound();
        }

        Path = await getPath.HandleAsync(new GetPathQuery(PlaceId, UserId), cancellationToken);
        if (Path.Any(section => section.Id == id) || Path is [.., { CanView: false }])
        {
            return NotFound();
        }

        Item = item;
        CanMoveHere = await GetPlaceAsync(item.SpaceId, PlaceId, cancellationToken) is { CanManage: true };
        BackUrl = await GetBackUrlAsync(item, cancellationToken);
        Places = await listPlaces.HandleAsync(
            new ListPlacesQuery(item.SpaceId, PlaceId, id, UserId, PageNumber), cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        // Where it is now, to go back to that list.
        var item = await getItem.HandleAsync(new GetItemQuery(id, UserId), cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        switch (await moveItem.HandleAsync(new MoveItemCommand(id, PlaceId, UserId), cancellationToken))
        {
            case MoveItemResult.ItemNotFound:
                return NotFound();

            case MoveItemResult.PlaceNotAllowed:
                IsPlaceGone = true;
                PlaceId = null;
                PageNumber = 1;
                Response.StatusCode = StatusCodes.Status409Conflict;
                return await OnGetAsync(id, cancellationToken);

            case MoveItemResult.Moved:
                this.ShowMessage("Sections.Moved");
                break;
        }

        return LocalRedirect(await GetBackUrlAsync(item, cancellationToken));
    }

    private async Task<string> GetBackUrlAsync(ItemDetails item, CancellationToken cancellationToken) =>
        Url.GetPlaceUrl(await GetPlaceAsync(item.SpaceId, item.SectionId, cancellationToken), isArranging: true);

    private Task<PlaceDetails?> GetPlaceAsync(long spaceId, long? sectionId, CancellationToken cancellationToken) =>
        getPlace.HandleAsync(new GetPlaceQuery(UserId, AccessPlace.ForNew(spaceId, sectionId)), cancellationToken);
}
