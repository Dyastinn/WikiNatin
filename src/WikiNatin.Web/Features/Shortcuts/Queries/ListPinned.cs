using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.Web.Features.Shortcuts;

public record ListPinnedQuery(long UserId);

public class ListPinnedHandler(WikiDbContext db, ListAboveHandler listAbove)
{
    // In the order they were pinned. Leaves out what the user can't view. There are only a few (SetPinHandler.MaxPinned),
    // or a few more after deleted ones came back from the recycle bin.
    public async Task<IReadOnlyList<SharedItem>> HandleAsync(ListPinnedQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        var items = await db.PinnedItems
            .Where(pinned => visible.Contains(pinned.NodeId))
            .OrderBy(pinned => pinned.PinnedAt)
            .ThenBy(pinned => pinned.NodeId)
            .Take(2 * SetPinHandler.MaxPinned)
            .Select(pinned => new
            {
                pinned.Node.Id,
                pinned.Node.Kind,
                pinned.Node.Title,
                pinned.Node.IsPrivate,
                Space = pinned.Node.Space.Name,
            })
            .ToListAsync(cancellationToken);
        var sections = await listAbove.HandleAsync(new ListAboveQuery([.. items.Select(item => item.Id)]), cancellationToken);
        return [.. items.Select(item => new SharedItem(
            item.Id, item.Kind, item.Title, item.IsPrivate, [item.Space, .. sections[item.Id]]))];
    }
}
