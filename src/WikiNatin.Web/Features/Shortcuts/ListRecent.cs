using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.Web.Features.Shortcuts;

public record ListRecentQuery(long UserId);

public class ListRecentHandler(WikiDbContext db, ListAboveHandler listAbove)
{
    private const int MaxShown = 8;

    // The pages the user opened last, the newest first. Leaves out what they can't view anymore.
    public async Task<IReadOnlyList<SharedItem>> HandleAsync(ListRecentQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        var items = await db.PageViews
            .Where(view => view.UserId == query.UserId && visible.Contains(view.NodeId))
            .OrderByDescending(view => view.ViewedAt)
            .ThenByDescending(view => view.NodeId)
            .Take(MaxShown)
            .Select(view => new
            {
                view.Node.Id,
                view.Node.Kind,
                view.Node.Title,
                view.Node.IsPrivate,
                Space = view.Node.Space.Name,
            })
            .ToListAsync(cancellationToken);
        var sections = await listAbove.HandleAsync(new ListAboveQuery([.. items.Select(item => item.Id)]), cancellationToken);
        return [.. items.Select(item => new SharedItem(
            item.Id, item.Kind, item.Title, item.IsPrivate, [item.Space, .. sections[item.Id]]))];
    }
}
