using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.RecycleBin;

// Filter is a part of a name.
public record ListDeletedQuery(string? Filter, int Page, int Size);

// Kind is null for a space. Above are the names of the space and sections it was in. Inside is how many sections and pages
// were deleted together with it. RestoreFirst is what it was in, when that was deleted too.
public record DeletedItem(
    long Id, NodeKind? Kind, string Name, IReadOnlyList<string> Above, DateTimeOffset DeletedAt, int Inside, string? RestoreFirst);

public class ListDeletedHandler(WikiDbContext db, ListAboveHandler listAbove)
{
    // Only for an Admin: nobody else can see what is deleted. The last deleted first. What was deleted together has the
    // same time, so only the section or space that someone deleted is listed, without everything in it.
    public async Task<CountedList<DeletedItem>> HandleAsync(ListDeletedQuery query, CancellationToken cancellationToken)
    {
        var spaces = db.Spaces.IgnoreQueryFilters().Where(space => space.DeletedAt != null)
            .Select(space => new { space.Id, Kind = (NodeKind?)null, space.Name, SpaceId = space.Id, Space = space.Name, space.DeletedAt });
        var items = db.Nodes.IgnoreQueryFilters()
            .Where(node => node.DeletedAt != null
                && (node.Space.DeletedAt == null || node.Space.DeletedAt != node.DeletedAt)
                && (node.ParentId == null || node.Parent!.DeletedAt == null || node.Parent.DeletedAt != node.DeletedAt))
            .Select(node => new
            {
                node.Id,
                Kind = (NodeKind?)node.Kind,
                Name = node.Title,
                node.SpaceId,
                Space = node.Space.Name,
                node.DeletedAt,
            });
        var all = items.Concat(spaces);
        foreach (var word in LikePatterns.From(query.Filter))
        {
            all = all.Where(item => EF.Functions.ILike(item.Name, word, LikePatterns.Escape));
        }

        var list = await all
            .OrderByDescending(item => item.DeletedAt)
            .ThenByDescending(item => item.Id)
            .ToCountedListAsync(query.Page, query.Size, cancellationToken);
        var ids = list.Items.Where(item => item.Kind is not null).Select(item => item.Id).ToArray();
        var above = await listAbove.HandleAsync(new ListAboveQuery(ids), cancellationToken);
        var first = await ListFirstAsync(ids, cancellationToken);
        var inside = await CountInsideAsync(
            ids, [.. list.Items.Where(item => item.Kind is null).Select(item => item.Id)], cancellationToken);
        return new CountedList<DeletedItem>(
            [.. list.Items.Select(item => new DeletedItem(
                item.Id,
                item.Kind,
                item.Name,
                item.Kind is null ? [] : [item.Space, .. above[item.Id]],
                item.DeletedAt!.Value,
                inside.GetValueOrDefault((item.Id, item.Kind is null)),
                item.Kind is null ? null : first.GetValueOrDefault(item.Id)))],
            list.Page,
            list.Size,
            list.Total);
    }

    // The space, or the highest section above it, that is deleted too.
    private async Task<Dictionary<long, string>> ListFirstAsync(long[] ids, CancellationToken cancellationToken) =>
        (await db.Database.SqlQuery<First>($"""
            WITH RECURSIVE above AS (
                SELECT id AS item_id, parent_id, space_id, NULL::text AS name, 0 AS steps_up
                FROM nodes
                WHERE id = ANY ({ids})
                UNION ALL
                SELECT above.item_id, parent.parent_id, above.space_id,
                    CASE WHEN parent.deleted_at IS NOT NULL THEN parent.title END, above.steps_up + 1
                FROM above
                JOIN nodes AS parent ON parent.id = above.parent_id
            )
            SELECT DISTINCT ON (item_id) item_id, name
            FROM (
                SELECT item_id, name::text AS name, steps_up FROM above WHERE name IS NOT NULL
                UNION ALL
                SELECT above.item_id, spaces.name::text, 1000000
                FROM above
                JOIN spaces ON spaces.id = above.space_id
                WHERE above.steps_up = 0 AND spaces.deleted_at IS NOT NULL
            ) AS deleted
            ORDER BY item_id, steps_up DESC
            """).ToListAsync(cancellationToken)).ToDictionary(item => item.ItemId, item => item.Name);

    private async Task<Dictionary<(long Id, bool IsSpace), int>> CountInsideAsync(
        long[] ids, long[] spaceIds, CancellationToken cancellationToken) =>
        (await db.Database.SqlQuery<Inside>($"""
            WITH RECURSIVE inside AS (
                SELECT id AS item_id, id, deleted_at, 0 AS depth
                FROM nodes
                WHERE id = ANY ({ids})
                UNION ALL
                SELECT inside.item_id, child.id, child.deleted_at, inside.depth + 1
                FROM nodes AS child
                JOIN inside ON child.parent_id = inside.id AND child.deleted_at = inside.deleted_at
            )
            SELECT item_id, false AS is_space, count(*)::int AS count FROM inside WHERE depth > 0 GROUP BY item_id
            UNION ALL
            SELECT spaces.id, true, count(*)::int
            FROM spaces
            JOIN nodes ON nodes.space_id = spaces.id AND nodes.deleted_at = spaces.deleted_at
            WHERE spaces.id = ANY ({spaceIds})
            GROUP BY spaces.id
            """).ToListAsync(cancellationToken)).ToDictionary(item => (item.ItemId, item.IsSpace), item => item.Count);

    private record First(long ItemId, string Name);

    private record Inside(long ItemId, bool IsSpace, int Count);
}
