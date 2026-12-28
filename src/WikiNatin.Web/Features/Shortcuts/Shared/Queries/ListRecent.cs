using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;

namespace WikiNatin.Web.Features.Shortcuts;

public record ListRecentQuery(long UserId);

public class ListRecentHandler(WikiDbContext db, AddPlacesHandler addPlaces)
{
    private const int MaxShown = 8;

    // The pages the user opened last, the newest first. Leaves out what they can't view anymore.
    public async Task<IReadOnlyList<ListedItem>> HandleAsync(ListRecentQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        var items = await db.PageViews
            .Where(view => view.UserId == query.UserId && visible.Contains(view.NodeId))
            .OrderByDescending(view => view.ViewedAt)
            .ThenByDescending(view => view.NodeId)
            .Take(MaxShown)
            .Select(view => new FoundItem(
                view.Node.Id, view.Node.Kind, view.Node.Title, view.Node.IsPrivate, view.Node.Space.Name))
            .ToListAsync(cancellationToken);

        return await addPlaces.HandleAsync(new AddPlacesQuery(items), cancellationToken);
    }
}
