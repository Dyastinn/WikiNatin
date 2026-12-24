using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Shortcuts;

public record ListFavoritesQuery(long UserId, int Page);

public class ListFavoritesHandler(WikiDbContext db, ListAboveHandler listAbove)
{
    // They are the first on Home, so a long list must not hide the rest.
    private const int PageSize = 8;

    // By name. Leaves out what the user can't view anymore. It comes back when they can.
    public async Task<PagedList<SharedItem>> HandleAsync(ListFavoritesQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        var items = await db.Favorites
            .Where(favorite => favorite.UserId == query.UserId && visible.Contains(favorite.NodeId))
            .OrderBy(favorite => favorite.Node.Title)
            .ThenBy(favorite => favorite.NodeId)
            .Select(favorite => new
            {
                favorite.Node.Id,
                favorite.Node.Kind,
                favorite.Node.Title,
                favorite.Node.IsPrivate,
                Space = favorite.Node.Space.Name,
            })
            .ToPagedListAsync(query.Page, cancellationToken, PageSize);
        var sections = await listAbove.HandleAsync(
            new ListAboveQuery([.. items.Items.Select(item => item.Id)]), cancellationToken);
        return new PagedList<SharedItem>(
            [.. items.Items.Select(item => new SharedItem(
                item.Id, item.Kind, item.Title, item.IsPrivate, [item.Space, .. sections[item.Id]]))],
            items.Page,
            items.HasMore);
    }
}
