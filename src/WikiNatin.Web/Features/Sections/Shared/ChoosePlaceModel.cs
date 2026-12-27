using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

// A page to choose where an item goes: Move and Copy. The view shows _PlacePath.cshtml and _PlaceList.cshtml.
public abstract class ChoosePlaceModel(
    GetItemHandler getItem, GetPlaceChoiceHandler getPlaceChoice, GetPlaceHandler getPlace) : PageModel
{
    // Shows the spaces to choose from, as ?spaces=true.
    [BindProperty(SupportsGet = true, Name = "spaces")]
    public bool IsChoosingSpace { get; set; }

    // The space that is open, as ?space=2. Without it, the space of the section, or the one the item is in.
    [BindProperty(SupportsGet = true, Name = "space")]
    public long? SpaceId { get; set; }

    // The section that is open, as ?to=5. Without it, the top level of the space.
    [BindProperty(SupportsGet = true, Name = "to")]
    public long? PlaceId { get; set; }

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Opened from the list while arranging it, as ?arrange=true, so that is where the person goes back to.
    [BindProperty(SupportsGet = true, Name = "arrange")]
    public bool IsArranging { get; set; }

    public PlaceChoice Choice { get; private set; } = null!;

    public ItemDetails Item => Choice.Item;

    // Where Cancel goes.
    public string BackUrl { get; private set; } = null!;

    // Someone else deleted or moved the section in the meantime.
    public bool IsPlaceGone { get; private set; }

    protected long UserId => User.GetUserId();

    // Null when there is no such item, or the user can't view it.
    protected Task<ItemDetails?> FindItemAsync(long id, CancellationToken cancellationToken) =>
        getItem.HandleAsync(new GetItemQuery(id, UserId), cancellationToken);

    // False when the item or the place can't be shown.
    protected async Task<bool> LoadAsync(long id, CancellationToken cancellationToken)
    {
        var item = await FindItemAsync(id, cancellationToken);
        var choice = item is null
            ? null
            : await getPlaceChoice.HandleAsync(
                new GetPlaceChoiceQuery(UserId, item, IsChoosingSpace, SpaceId, PlaceId, PageNumber), cancellationToken);
        if (choice is null)
        {
            return false;
        }

        Choice = choice;
        BackUrl = await GetBackUrlAsync(choice.Item, cancellationToken);
        return true;
    }

    // Starts choosing again where the item is, with a message.
    protected void AskForAnotherPlace()
    {
        IsPlaceGone = true;
        SpaceId = null;
        PlaceId = null;
        PageNumber = 1;
        Response.StatusCode = StatusCodes.Status409Conflict;
    }

    // The item, or the list it is in while arranging. Home when the user can't open that.
    protected Task<string> GetBackUrlAsync(ItemDetails item, CancellationToken cancellationToken) => IsArranging
        ? GetUrlAsync(AccessPlace.ForNew(item.SpaceId, item.SectionId), cancellationToken, isArranging: true)
        : GetUrlAsync(AccessPlace.ForNode(item.Id), cancellationToken);

    protected async Task<string> GetUrlAsync(
        AccessPlace place, CancellationToken cancellationToken, bool isArranging = false) =>
        Url.GetPlaceUrl(await getPlace.HandleAsync(new GetPlaceQuery(UserId, place), cancellationToken), isArranging);
}
