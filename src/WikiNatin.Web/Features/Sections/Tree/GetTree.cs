using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// Path is where the reader is: the current section and all above it. PageId is the current page.
// AlsoOpen are other sections to show opened. Those in another space, or deleted, are ignored.
public record GetTreeQuery(long SpaceId, IReadOnlyList<long> Path, long? PageId, IReadOnlyList<long> AlsoOpen);

public class GetTreeHandler(WikiDbContext db)
{
    // The top level of the space and what is in each open section. Long levels are cut off after one list page,
    // but where the reader is always stays in the tree. The space must have been checked already.
    public async Task<TreeLevel> HandleAsync(GetTreeQuery query, CancellationToken cancellationToken)
    {
        long[] openSections = [.. query.Path, .. query.AlsoOpen];
        long[] alwaysShown = query.PageId is null ? [.. query.Path] : [.. query.Path, query.PageId.Value];

        // Numbers the rows of each level, which LINQ can't do. {...} becomes a SQL parameter.
        // The order is the same as in ListChildrenHandler. One extra row tells whether a level has more.
        var rows = await db.Database.SqlQuery<Row>($"""
            SELECT id, parent_id, kind, title, place
            FROM (
                SELECT id, parent_id, kind, title,
                    row_number() OVER (PARTITION BY parent_id ORDER BY kind DESC, title, id) AS place
                FROM nodes
                WHERE space_id = {query.SpaceId}
                    AND deleted_at IS NULL
                    AND (parent_id IS NULL OR parent_id = ANY ({openSections}))
            ) AS level
            WHERE place <= {PagedList.PageSize + 1} OR id = ANY ({alwaysShown})
            ORDER BY place
            """).ToListAsync(cancellationToken);

        var levels = rows.ToLookup(row => row.ParentId);
        return BuildLevel(null);

        TreeLevel BuildLevel(long? sectionId) => new(
            query.SpaceId,
            sectionId,
            [.. levels[sectionId]
                .Where(row => row.Place <= PagedList.PageSize || alwaysShown.Contains(row.Id))
                .Select(row => new TreeItem(
                    row.Id, row.Kind, row.Title, openSections.Contains(row.Id) ? BuildLevel(row.Id) : null))],
            levels[sectionId].Any(row => row.Place > PagedList.PageSize));
    }

    private record Row(long Id, long? ParentId, NodeKind Kind, string Title, long Place);
}
