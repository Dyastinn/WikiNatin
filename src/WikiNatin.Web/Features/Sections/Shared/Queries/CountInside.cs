using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Without a section, everything in the space.
public record CountInsideQuery(long SpaceId, long? SectionId, long UserId);

// Hidden is how many of them the user can't view.
public record InsideCount(int Pages, int Sections, int Hidden);

public class CountInsideHandler(WikiDbContext db)
{
    // Counts at every level below the space or section, without that itself.
    public Task<InsideCount> HandleAsync(CountInsideQuery query, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<InsideCount>($"""
            WITH RECURSIVE inside AS (
                SELECT id, kind
                FROM nodes
                WHERE space_id = {query.SpaceId}
                    AND parent_id IS NOT DISTINCT FROM {query.SectionId}
                    AND deleted_at IS NULL
                UNION ALL
                SELECT child.id, child.kind
                FROM nodes AS child
                JOIN inside ON child.parent_id = inside.id
                WHERE child.deleted_at IS NULL
            )
            SELECT
                (count(*) FILTER (WHERE kind = {(int)NodeKind.Page}))::int AS pages,
                (count(*) FILTER (WHERE kind = {(int)NodeKind.Section}))::int AS sections,
                (count(*) FILTER (WHERE access.node_id IS NULL))::int AS hidden
            FROM inside
            LEFT JOIN access_in_spaces({query.UserId}, {query.SpaceId}) AS access ON access.node_id = inside.id
            """).SingleAsync(cancellationToken);
}
