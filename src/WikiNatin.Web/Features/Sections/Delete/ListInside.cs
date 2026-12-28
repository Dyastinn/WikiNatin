using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record ListInsideQuery(long SpaceId, long SectionId, long UserId);

// More is how many the user can view that are not in the list, because it is long.
public record InsideList(IReadOnlyList<InsideItem> Items, int More);

// Without CanView, it is only the name of a section with something in it that the user can view (D13).
public record InsideItem(long Id, NodeKind Kind, string Title, bool IsPrivate, bool CanView, IReadOnlyList<InsideItem> Inside);

public class ListInsideHandler(WikiDbContext db)
{
    public const int MaxItems = 200;

    // What is in a section at every level, in the order of the tree, as far as the user can view it.
    public async Task<InsideList> HandleAsync(ListInsideQuery query, CancellationToken cancellationToken)
    {
        // Goes down one level at a time, which LINQ can't do. {...} becomes a SQL parameter.
        // A section always comes before what is in it, so what is cut off never leaves something without its section.
        var rows = await db.Database.SqlQuery<Row>($"""
            WITH RECURSIVE visible AS MATERIALIZED (
                SELECT node_id FROM access_in_spaces({query.UserId}, {query.SpaceId})
            ),
            inside AS (
                SELECT id, parent_id, kind, title, is_private, ARRAY[id] AS path, ARRAY[position, id] AS place
                FROM nodes
                WHERE parent_id = {query.SectionId} AND deleted_at IS NULL
                UNION ALL
                SELECT child.id, child.parent_id, child.kind, child.title, child.is_private,
                    inside.path || child.id, inside.place || ARRAY[child.position, child.id]
                FROM nodes AS child
                JOIN inside ON child.parent_id = inside.id
                WHERE child.deleted_at IS NULL
            ),
            named AS (
                SELECT DISTINCT unnest(path) AS id
                FROM inside
                JOIN visible ON visible.node_id = inside.id
            )
            SELECT inside.id, parent_id, kind, title,
                is_private AND node_id IS NOT NULL AS is_private,
                node_id IS NOT NULL AS can_view,
                (count(*) OVER ())::int AS total
            FROM inside
            JOIN named ON named.id = inside.id
            LEFT JOIN visible ON visible.node_id = inside.id
            ORDER BY place
            LIMIT {MaxItems}
            """).ToListAsync(cancellationToken);

        var levels = rows.ToLookup(row => row.ParentId);
        return new InsideList(BuildLevel(query.SectionId), rows.Count == 0 ? 0 : rows[0].Total - rows.Count);

        IReadOnlyList<InsideItem> BuildLevel(long sectionId) =>
            [.. levels[sectionId].Select(row => new InsideItem(
                row.Id, row.Kind, row.Title, row.IsPrivate, row.CanView, BuildLevel(row.Id)))];
    }

    private record Row(long Id, long ParentId, NodeKind Kind, string Title, bool IsPrivate, bool CanView, int Total);
}
