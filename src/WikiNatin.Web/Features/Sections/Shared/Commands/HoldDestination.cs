using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

// Call this inside a transaction, before an item is moved or copied. Without a section, the destination is the top level
// of SpaceId, or of the item's own space.
public record HoldDestinationCommand(ItemDetails Item, long? SectionId, long? SpaceId, long UserId, bool IsMove);

// Path are the sections from the space down to the destination.
public record Destination(PlaceDetails Place, long? SectionId, int Position, IReadOnlyList<PathSection> Path)
{
    public long SpaceId => Place.SpaceId;
}

public class HoldDestinationHandler(
    WikiDbContext db, GetItemHandler getItem, HoldPlaceHandler holdPlace, GetPlaceHandler getPlace, GetPathHandler getPath)
{
    // Null when the section or space is gone or hidden from the user, or the section is inside the item itself. Nobody
    // else can change the destination until the transaction ends. The caller checks what the user can do there.
    public async Task<Destination?> HandleAsync(HoldDestinationCommand command, CancellationToken cancellationToken)
    {
        var section = command.SectionId is null
            ? null
            : await getItem.HandleAsync(new GetItemQuery(command.SectionId.Value, command.UserId), cancellationToken);
        if (command.SectionId is not null && section is null)
        {
            return null;
        }

        var spaceId = section?.SpaceId ?? command.SpaceId ?? command.Item.SpaceId;
        if (command.IsMove)
        {
            await LockBothAsync(command.Item.SpaceId, spaceId, cancellationToken);
        }

        var position = await holdPlace.HandleAsync(new HoldPlaceCommand(spaceId, command.SectionId), cancellationToken);
        var place = await getPlace.HandleAsync(
            new GetPlaceQuery(command.UserId, AccessPlace.ForNew(spaceId, command.SectionId)), cancellationToken);
        var path = await getPath.HandleAsync(new GetPathQuery(command.SectionId, command.UserId), cancellationToken);
        var isInsideItself = path.Any(above => above.Id == command.Item.Id);
        return position is null || place is null || isInsideItself
            ? null
            : new Destination(place, command.SectionId, position.Value, path);
    }

    // Without this, two people could each put one section into the other at the same moment, and both would disappear from
    // the space. Always the lowest id first, so two moves in opposite directions don't wait for each other forever.
    private async Task LockBothAsync(long fromId, long toId, CancellationToken cancellationToken)
    {
        foreach (var id in new[] { fromId, toId }.Distinct().Order())
        {
            await db.LockTreeAsync(id, cancellationToken);
        }
    }
}
