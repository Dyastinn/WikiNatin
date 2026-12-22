using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Puts a page or section, with everything in it, at the end of another section of the same space.
// Without a section, it goes to the top level.
public record MoveItemCommand(long Id, long? SectionId);

public enum MoveItemResult
{
    Moved,
    AlreadyThere,
    ItemNotFound,

    // The section is gone, is in another space, or is inside the item itself.
    PlaceNotAllowed,
}

public class MoveItemHandler(
    WikiDbContext db, GetItemHandler getItem, HoldPlaceHandler holdPlace, GetPathHandler getPath)
{
    public async Task<MoveItemResult> HandleAsync(MoveItemCommand command, CancellationToken cancellationToken)
    {
        var item = await getItem.HandleAsync(new GetItemQuery(command.Id), cancellationToken);
        if (item is null)
        {
            return MoveItemResult.ItemNotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var position = await holdPlace.HandleAsync(
            new HoldPlaceCommand(item.SpaceId, command.SectionId), cancellationToken);
        if (position is null)
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        // Nobody else can change the tree from here on. Without that, two people could each put one section
        // into the other at the same moment, and both would disappear from the space.
        var path = await getPath.HandleAsync(new GetPathQuery(command.SectionId), cancellationToken);
        if (path.Any(section => section.Id == command.Id))
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        item = await getItem.HandleAsync(new GetItemQuery(command.Id), cancellationToken);
        if (item is null)
        {
            return MoveItemResult.ItemNotFound;
        }

        if (item.SectionId == command.SectionId)
        {
            return MoveItemResult.AlreadyThere;
        }

        await db.Nodes
            .Where(node => node.Id == command.Id)
            .ExecuteUpdateAsync(
                node => node.SetProperty(n => n.ParentId, command.SectionId).SetProperty(n => n.Position, position.Value),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MoveItemResult.Moved;
    }
}
