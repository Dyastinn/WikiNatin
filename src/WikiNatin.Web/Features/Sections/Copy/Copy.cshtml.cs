using Microsoft.AspNetCore.Mvc;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

public class CopyModel(
    RequireAccessHandler requireAccess,
    GetPlaceHandler getPlace,
    GetItemHandler getItem,
    GetPlaceChoiceHandler getPlaceChoice,
    CopyItemHandler copyItem) : ChoosePlaceModel(getItem, getPlaceChoice, getPlace)
{
    private readonly GetPlaceHandler getPlace = getPlace;

    [BindProperty]
    public SectionForm Form { get; set; } = new();

    // What is copied, with its kind and whether it is private.
    public PlaceDetails Source { get; private set; } = null!;

    // place-name.js sends the name along, so what was typed stays when another place is opened.
    public async Task<IActionResult> OnGetAsync(long id, string? name, CancellationToken cancellationToken)
    {
        // Otherwise a wrong ?to= would silently mean the top level.
        if (!ModelState.IsValid)
        {
            return NotFound();
        }

        var result = await ShowAsync(id, cancellationToken);
        Form.Name = name ?? Source?.Name;
        return result;
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        // A wrong address, not a wrong name.
        if (ModelState.Any(field => !field.Key.StartsWith("Form.", StringComparison.Ordinal) && field.Value!.Errors.Count > 0))
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return await ShowAsync(id, cancellationToken);
        }

        var result = await copyItem.HandleAsync(
            new CopyItemCommand(id, Form.Name!, UserId, PlaceId, SpaceId), cancellationToken);
        switch (result.Status)
        {
            case CopyItemStatus.ItemNotFound:
                return NotFound();

            case CopyItemStatus.PlaceNotAllowed:
                AskForAnotherPlace();
                return await ShowAsync(id, cancellationToken);
        }

        this.ShowMessage("Sections.Copied");
        return LocalRedirect(Url.GetPlaceUrl(await getPlace.HandleAsync(
            new GetPlaceQuery(UserId, AccessPlace.ForNode(result.CopyId)), cancellationToken)));
    }

    private async Task<IActionResult> ShowAsync(long id, CancellationToken cancellationToken)
    {
        Source = await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.View), cancellationToken);
        return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
    }
}
