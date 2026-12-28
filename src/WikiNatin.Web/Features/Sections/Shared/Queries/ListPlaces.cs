using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// The sections directly in a section, or at the top level of the space, to choose where an item goes.
public record ListPlacesQuery(long SpaceId, long? SectionId, long ItemId, long UserId, int Page);

public class ListPlacesHandler(WikiDbContext db)
{
    // Leaves out the item itself, because a section can't go into itself, and what the user can't view.
    // Sections inside a hidden one are at the top level here. Otherwise nobody could choose them.
    public Task<PagedList<PathSection>> HandleAsync(ListPlacesQuery query, CancellationToken cancellationToken) =>
        // Works out once what the user can view. LINQ would ask again for every row.
        db.Database.SqlQuery<Place>($"""
            WITH visible AS MATERIALIZED (
                SELECT node_id FROM access_in_spaces({query.UserId}, {query.SpaceId})
            )
            SELECT id, title, position
            FROM nodes
            JOIN visible ON visible.node_id = nodes.id
            LEFT JOIN visible AS above ON above.node_id = nodes.parent_id
            WHERE space_id = {query.SpaceId}
                AND kind = {(int)NodeKind.Section}
                AND id <> {query.ItemId}
                AND (parent_id IS NOT DISTINCT FROM {query.SectionId}
                    OR ({query.SectionId}::bigint IS NULL AND above.node_id IS NULL))
            """)
            .OrderBy(place => place.Position)
            .ThenBy(place => place.Id)
            .Select(place => new PathSection(place.Id, place.Title, true))
            .ToPagedListAsync(query.Page, cancellationToken);

    private record Place(long Id, string Title, int Position);
}
