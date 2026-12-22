using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// Shows one level of the space at a time, so it also works in a space with thousands of sections.
// tree-drop.js sends the same form after dragging something to the sidebar.
public class MoveModel(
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

    // Someone else deleted or moved the section in the meantime.
    public bool IsPlaceGone { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        // Otherwise a wrong ?to= would silently mean the top level.
        if (!ModelState.IsValid)
        {
            return NotFound();
        }

        var item = await getItem.HandleAsync(new GetItemQuery(id), cancellationToken);
        if (item is null
            || !await checkPlace.HandleAsync(new CheckPlaceQuery(item.SpaceId, PlaceId), cancellationToken))
        {
            return NotFound();
        }

        Path = await getPath.HandleAsync(new GetPathQuery(PlaceId), cancellationToken);
        if (Path.Any(section => section.Id == id))
        {
            return NotFound();
        }

        Item = item;
        Places = await listPlaces.HandleAsync(
            new ListPlacesQuery(item.SpaceId, PlaceId, id, PageNumber), cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        // Where it is now, to go back to that list.
        var item = await getItem.HandleAsync(new GetItemQuery(id), cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        switch (await moveItem.HandleAsync(new MoveItemCommand(id, PlaceId), cancellationToken))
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

        return item.SectionId is null
            ? RedirectToPage("/Spaces/View/View", new { id = item.SpaceId, arrange = "true" })
            : RedirectToPage("/Sections/View/View", new { id = item.SectionId, arrange = "true" });
    }
}
