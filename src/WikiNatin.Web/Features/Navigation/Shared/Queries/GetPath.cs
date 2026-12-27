using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Navigation;

public record GetPathQuery(long? SectionId, long UserId);

// Without CanView, only the name can be shown, not a link (D13).
public record PathSection(long Id, string Title, bool CanView);

public class GetPathHandler(WikiDbContext db)
{
    // The section and everything above it, from the top down. Empty at the top level of a space.
    public async Task<IReadOnlyList<PathSection>> HandleAsync(GetPathQuery query, CancellationToken cancellationToken)
    {
        if (query.SectionId is null)
        {
            return [];
        }

        // Goes up one parent at a time, which LINQ can't do in one query. {...} becomes a SQL parameter.
        return await db.Database.SqlQuery<PathSection>($"""
            WITH RECURSIVE path AS (
                SELECT id, title, parent_id, 0 AS steps_up
                FROM nodes
                WHERE id = {query.SectionId} AND deleted_at IS NULL
                UNION ALL
                SELECT parent.id, parent.title, parent.parent_id, path.steps_up + 1
                FROM nodes AS parent
                JOIN path ON parent.id = path.parent_id
                WHERE parent.deleted_at IS NULL
            )
            SELECT id, title, access_to_node({query.UserId}, id) > 0 AS can_view FROM path ORDER BY steps_up DESC
            """).ToListAsync(cancellationToken);
    }
}
