using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Navigation;

// Path is where the reader is: the current section and all above it. PageId is the current page.
// AlsoOpen are other sections to show opened. Those in another space, or deleted, are ignored.
// With a section, only what is in it. Otherwise the whole space.
public record GetTreeQuery(
    long SpaceId, long UserId, IReadOnlyList<long> Path, long? PageId, IReadOnlyList<long> AlsoOpen,
    long? SectionId = null);

public class GetTreeHandler(WikiDbContext db)
{
    // The top level and what is in each open section, as far as the user can view it. Long levels are cut off after one
    // list page, but where the reader is always stays in the tree. A section the user can't view is only there when
    // they can view something in it. It is always open, because nobody can open it.
    public async Task<TreeLevel> HandleAsync(GetTreeQuery query, CancellationToken cancellationToken)
    {
        long[] openSections = [.. query.Path, .. query.AlsoOpen];
        long[] alwaysShown = query.PageId is null ? [.. query.Path] : [.. query.Path, query.PageId.Value];

        // Numbers the rows of each level, which LINQ can't do. {...} becomes a SQL parameter.
        // The order is the same as in ListChildrenHandler. One extra row tells whether a level has more.
        var rows = await db.Database.SqlQuery<Row>($"""
            WITH RECURSIVE visible AS MATERIALIZED (
                SELECT node_id, level FROM access_in_spaces({query.UserId}, {query.SpaceId})
            ),
            only_names AS (
                SELECT parent_id AS id
                FROM nodes
                JOIN visible ON visible.node_id = nodes.id
                LEFT JOIN visible AS above ON above.node_id = nodes.parent_id
                WHERE parent_id IS NOT NULL AND above.node_id IS NULL
                UNION
                SELECT parent_id
                FROM nodes
                JOIN only_names ON only_names.id = nodes.id
                LEFT JOIN visible AS above ON above.node_id = nodes.parent_id
                WHERE parent_id IS NOT NULL AND above.node_id IS NULL
            )
            SELECT id, parent_id, kind, title, is_private, level, place
            FROM (
                SELECT id, parent_id, kind, title,
                    is_private AND node_id IS NOT NULL AS is_private,
                    coalesce(level, 0) AS level,
                    row_number() OVER (PARTITION BY parent_id ORDER BY position, id) AS place
                FROM nodes
                LEFT JOIN visible ON visible.node_id = nodes.id
                WHERE space_id = {query.SpaceId}
                    AND deleted_at IS NULL
                    AND (node_id IS NOT NULL OR id IN (SELECT id FROM only_names))
                    AND (parent_id IS NOT DISTINCT FROM {query.SectionId}
                        OR parent_id = ANY ({openSections})
                        OR parent_id IN (SELECT id FROM only_names))
            ) AS items
            WHERE place <= {PagedList.PageSize + 1} OR id = ANY ({alwaysShown})
            ORDER BY place
            """).ToListAsync(cancellationToken);

        var levels = rows.ToLookup(row => row.ParentId);
        return BuildLevel(query.SectionId);

        TreeLevel BuildLevel(long? sectionId) => new(
            query.SpaceId,
            sectionId,
            [.. levels[sectionId]
                .Where(row => row.Place <= PagedList.PageSize || alwaysShown.Contains(row.Id))
                .Select(row => new TreeItem(
                    row.Id, row.Kind, row.Title, row.IsPrivate, row.Level, IsOpen(row) ? BuildLevel(row.Id) : null))],
            levels[sectionId].Any(row => row.Place > PagedList.PageSize));

        bool IsOpen(Row row) => openSections.Contains(row.Id) || row.Level == AccessLevel.None;
    }

    private record Row(long Id, long? ParentId, NodeKind Kind, string Title, bool IsPrivate, AccessLevel Level, long Place);
}
