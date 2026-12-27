using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;

namespace WikiNatin.Web.Features.Shortcuts;

public record ListPinnedQuery(long UserId);

public class ListPinnedHandler(WikiDbContext db, AddPlacesHandler addPlaces)
{
    // In the order they were pinned. Leaves out what the user can't view. There are only a few (SetPinHandler.MaxPinned),
    // or a few more after deleted ones came back from the recycle bin.
    public async Task<IReadOnlyList<ListedItem>> HandleAsync(ListPinnedQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        var items = await db.PinnedItems
            .Where(pinned => visible.Contains(pinned.NodeId))
            .OrderBy(pinned => pinned.PinnedAt)
            .ThenBy(pinned => pinned.NodeId)
            .Take(2 * SetPinHandler.MaxPinned)
            .Select(pinned => new FoundItem(
                pinned.Node.Id, pinned.Node.Kind, pinned.Node.Title, pinned.Node.IsPrivate, pinned.Node.Space.Name))
            .ToListAsync(cancellationToken);

        return await addPlaces.HandleAsync(new AddPlacesQuery(items), cancellationToken);
    }
}
