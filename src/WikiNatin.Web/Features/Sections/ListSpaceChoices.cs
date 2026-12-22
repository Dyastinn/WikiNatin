using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// The spaces to choose from when something is moved or copied. With an id, only that one.
public record ListSpaceChoicesQuery(long UserId, long? SpaceId = null, int Page = 1);

public record SpaceChoice(long Id, string Name);

public class ListSpaceChoicesHandler(WikiDbContext db)
{
    // What the user can view, and what has a section they can view (D13).
    public Task<PagedList<SpaceChoice>> HandleAsync(ListSpaceChoicesQuery query, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<SpaceChoice>($"""
            SELECT id, name
            FROM spaces
            WHERE deleted_at IS NULL
                AND ({query.SpaceId}::bigint IS NULL OR id = {query.SpaceId})
                AND (access_to_space({query.UserId}, id) > 0
                    OR id IN (
                        SELECT nodes.space_id
                        FROM access_in_spaces({query.UserId}, {query.SpaceId}) AS access
                        JOIN nodes ON nodes.id = access.node_id
                        WHERE nodes.kind = {(int)NodeKind.Section}))
            """)
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .ToPagedListAsync(query.Page, cancellationToken);
}
