using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Shortcuts;

public record IsFavoriteQuery(long UserId, long ItemId);

public class IsFavoriteHandler(WikiDbContext db)
{
    public Task<bool> HandleAsync(IsFavoriteQuery query, CancellationToken cancellationToken) =>
        db.Favorites.AnyAsync(
            favorite => favorite.UserId == query.UserId && favorite.NodeId == query.ItemId, cancellationToken);
}
