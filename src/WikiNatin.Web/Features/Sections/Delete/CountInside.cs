using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record CountInsideQuery(long SectionId);

public record InsideCount(int Pages, int Sections);

public class CountInsideHandler(WikiDbContext db)
{
    // Counts at every level below the section, without the section itself.
    public Task<InsideCount> HandleAsync(CountInsideQuery query, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<InsideCount>($"""
            WITH RECURSIVE inside AS (
                SELECT id, kind
                FROM nodes
                WHERE parent_id = {query.SectionId} AND deleted_at IS NULL
                UNION ALL
                SELECT child.id, child.kind
                FROM nodes AS child
                JOIN inside ON child.parent_id = inside.id
                WHERE child.deleted_at IS NULL
            )
            SELECT
                (count(*) FILTER (WHERE kind = {(int)NodeKind.Page}))::int AS pages,
                (count(*) FILTER (WHERE kind = {(int)NodeKind.Section}))::int AS sections
            FROM inside
            """).SingleAsync(cancellationToken);
}
