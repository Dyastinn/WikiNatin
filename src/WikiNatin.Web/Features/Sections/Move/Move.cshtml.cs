using Microsoft.AspNetCore.Mvc;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// tree-drop.js sends the same form after dragging something to the sidebar.
public class MoveModel(
    RequireAccessHandler requireAccess,
    GetPlaceHandler getPlace,
    GetItemHandler getItem,
    GetPlaceChoiceHandler getPlaceChoice,
    ListMoveChangesHandler listChanges,
    CountInsideHandler countInside,
    MoveItemHandler moveItem) : ChoosePlaceModel(getItem, getPlaceChoice, getPlace)
{
    private readonly GetItemHandler getItem = getItem;

    // The changes in access the person saw before pressing the button.
    [BindProperty]
    public string? SeenChanges { get; set; }

    // Who can do more or less when it moves here.
    public MoveChanges Changes { get; private set; } = new([]);

    // What is in the item that the user can't view.
    public int HiddenCount { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        // Otherwise a wrong ?to= would silently mean the top level.
        if (!ModelState.IsValid)
        {
            return NotFound();
        }

        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Manage), cancellationToken);
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        // Needs manage on the open place too, because a move can widen who sees the item (D3).
        if (Choice is { Space: not null, IsThere: false, Level: AccessLevel.Manage })
        {
            Changes = await listChanges.HandleAsync(
                new ListMoveChangesQuery(UserId, id, AccessPlace.ForNew(Choice.Space.Id, Choice.SectionId)), cancellationToken);
            HiddenCount = (await countInside.HandleAsync(
                new CountInsideQuery(Item.SpaceId, id, UserId), cancellationToken)).Hidden;
        }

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

        switch (await moveItem.HandleAsync(new MoveItemCommand(
            id, PlaceId, UserId, SpaceId, SeenChanges), cancellationToken))
        {
            case MoveItemResult.ItemNotFound:
                return NotFound();

            case MoveItemResult.PlaceNotAllowed:
                AskForAnotherPlace();
                return await OnGetAsync(id, cancellationToken);

            // Shows who gains or loses access, with the button again. tree-drop.js then opens this page.
            case MoveItemResult.NotConfirmed:
                return await OnGetAsync(id, cancellationToken);

            case MoveItemResult.Moved:
                this.ShowMessage("Sections.Moved");
                break;
        }

        return LocalRedirect(await GetBackUrlAsync(item, cancellationToken));
    }
}
