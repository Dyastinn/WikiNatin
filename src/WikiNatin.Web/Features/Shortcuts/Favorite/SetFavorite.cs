using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Shortcuts;

public record SetFavoriteCommand(long UserId, long ItemId, bool IsFavorite);

public class SetFavoriteHandler(WikiDbContext db, RequireAccessHandler requireAccess)
{
    // Returns the section or page. Doing the same twice changes nothing.
    public async Task<PlaceDetails> HandleAsync(SetFavoriteCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.ItemId), AccessLevel.View), cancellationToken);
        if (command.IsFavorite)
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO favorites (user_id, node_id, added_at)
                VALUES ({command.UserId}, {command.ItemId}, {DateTimeOffset.UtcNow})
                ON CONFLICT DO NOTHING
                """,
                cancellationToken);
        }
        else
        {
            await db.Favorites
                .Where(favorite => favorite.UserId == command.UserId && favorite.NodeId == command.ItemId)
                .ExecuteDeleteAsync(cancellationToken);
        }

        return place;
    }
}
