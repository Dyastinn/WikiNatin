using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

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
public record ReorderItemCommand(long Id, ReorderTo To, long? NeighborId = null);

public record ReorderedItem(long SpaceId, long? SectionId, bool IsChanged);

public class ReorderItemHandler(WikiDbContext db)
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

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockTreeAsync(item.SpaceId, cancellationToken);

        var ids = await db.Nodes
            .Where(node => node.SpaceId == item.SpaceId && node.ParentId == item.ParentId)
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => node.Id)
            .ToListAsync(cancellationToken);
        var isChanged = Reorder(ids, command);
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

    private static bool Reorder(List<long> ids, ReorderItemCommand command)
    {
        var from = ids.IndexOf(command.Id);
        var neighbor = command.To switch
        {
            ReorderTo.Up => from - 1,
            ReorderTo.Down => from + 1,
            _ => ids.IndexOf(command.NeighborId ?? 0),
        };
        if (from < 0 || neighbor < 0 || neighbor >= ids.Count || neighbor == from)
        {
            return false;
        }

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
