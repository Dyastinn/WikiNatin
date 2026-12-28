using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

public enum ReorderTo
{
    Up,
    Down,

    // Next to NeighborId, where a person dropped it.
    Above,
    Below,
}

// Changes the place of a page or section among what is in the same space or section.
public record ReorderItemCommand(long Id, ReorderTo To, long UserId, long? NeighborId = null);

public record ReorderedItem(long SpaceId, long? SectionId, bool IsChanged);

public class ReorderItemHandler(WikiDbContext db, RequireAccessHandler requireAccess)
{
    // Null when there is no such item. Nothing changes when it is already there, or the neighbor is gone.
    public async Task<ReorderedItem?> HandleAsync(ReorderItemCommand command, CancellationToken cancellationToken)
    {
        var item = await db.Nodes
            .Where(node => node.Id == command.Id)
            .Select(node => new { node.SpaceId, node.ParentId })
            .SingleOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            return null;
        }

        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.View), cancellationToken);

        // Whoever can view the item may know that it is there, also when they can't view what it is in.
        var level = await db.Nodes
            .Where(node => node.Id == command.Id)
            .Select(node => node.ParentId == null
                ? db.AccessToSpace(command.UserId, node.SpaceId)
                : db.AccessToNode(command.UserId, node.ParentId.Value))
            .SingleOrDefaultAsync(cancellationToken);
        if (level < AccessLevel.Edit)
        {
            throw new NoAccessException(canView: true);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockTreeAsync(item.SpaceId, cancellationToken);

        var visible = db.AccessInSpaces(command.UserId, item.SpaceId).Select(access => access.NodeId);
        var siblings = await db.Nodes
            .Where(node => node.SpaceId == item.SpaceId && node.ParentId == item.ParentId)
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => new { node.Id, CanView = visible.Contains(node.Id) })
            .ToListAsync(cancellationToken);
        var ids = siblings.ConvertAll(node => node.Id);
        var isChanged = Reorder(ids, siblings.Where(node => node.CanView).Select(node => node.Id).ToList(), command);
        if (isChanged)
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE nodes SET position = place.position
                FROM unnest({ids}) WITH ORDINALITY AS place (id, position)
                WHERE nodes.id = place.id AND nodes.position <> place.position
                """, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReorderedItem(item.SpaceId, item.ParentId, isChanged);
    }

    // Goes past the neighbor that the person sees. What they can't view doesn't count, or nothing would seem to happen.
    private static bool Reorder(List<long> ids, List<long> visible, ReorderItemCommand command)
    {
        var place = visible.IndexOf(command.Id);
        var next = command.To switch
        {
            ReorderTo.Up => place - 1,
            ReorderTo.Down => place + 1,
            _ => visible.IndexOf(command.NeighborId ?? 0),
        };
        if (place < 0 || next < 0 || next >= visible.Count || next == place)
        {
            return false;
        }

        var from = ids.IndexOf(command.Id);
        var neighbor = ids.IndexOf(visible[next]);

        var to = command.To is ReorderTo.Down or ReorderTo.Below ? neighbor + 1 : neighbor;
        if (to > from)
        {
            to--; // Taking the item out moves everything after it up by one.
        }

        ids.RemoveAt(from);
        ids.Insert(to, command.Id);
        return to != from;
    }
}
