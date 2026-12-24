using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Shortcuts;

public record SetPinCommand(long UserId, long ItemId, bool IsPinned);

// IsSaved is false when there are too many already.
public record SetPinResult(PlaceDetails Place, bool IsSaved);

public class SetPinHandler(WikiDbContext db, RequireAccessHandler requireAccess)
{
    // A few, so people still see them.
    public const int MaxPinned = 10;

    // Only for an Admin (Program.cs). Doing the same twice changes nothing.
    public async Task<SetPinResult> HandleAsync(SetPinCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.ItemId), AccessLevel.Manage), cancellationToken);
        if (!command.IsPinned)
        {
            await db.PinnedItems.Where(pinned => pinned.NodeId == command.ItemId).ExecuteDeleteAsync(cancellationToken);
            return new SetPinResult(place, true);
        }

        if (await db.PinnedItems.CountAsync(pinned => pinned.NodeId != command.ItemId, cancellationToken) >= MaxPinned)
        {
            return new SetPinResult(place, false);
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO pinned_items (node_id, pinned_at)
            VALUES ({command.ItemId}, {DateTimeOffset.UtcNow})
            ON CONFLICT DO NOTHING
            """,
            cancellationToken);
        return new SetPinResult(place, true);
    }
}
