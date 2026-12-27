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
            SELECT
                (count(*) FILTER (WHERE kind = {(int)NodeKind.Page}))::int AS pages,
                (count(*) FILTER (WHERE kind = {(int)NodeKind.Section}))::int AS sections,
                (count(*) FILTER (WHERE access.node_id IS NULL))::int AS hidden
            FROM nodes
            LEFT JOIN access_in_spaces({query.UserId}, {query.SpaceId}) AS access ON access.node_id = nodes.id
            WHERE space_id = {query.SpaceId}
                AND deleted_at IS NULL
                AND ({query.SectionId}::bigint IS NULL
                    OR (id <> {query.SectionId} AND id IN (SELECT node_id FROM node_and_inside({query.SectionId}))))
            """).SingleAsync(cancellationToken);
}
