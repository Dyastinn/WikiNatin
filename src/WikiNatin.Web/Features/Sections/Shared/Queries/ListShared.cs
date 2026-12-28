using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

public record ListSharedQuery(long UserId, int Page);

public class ListSharedHandler(WikiDbContext db, AddPlacesHandler addPlaces)
{
    // The sections and pages the user can view without being able to view what they are in. No list shows them there,
    // so this is the way in (D13).
    public async Task<PagedList<ListedItem>> HandleAsync(ListSharedQuery query, CancellationToken cancellationToken)
    {
        // Works out once what the user can view. LINQ would ask again for every row.
        var items = await db.Database.SqlQuery<Shared>($"""
            WITH visible AS MATERIALIZED (
                SELECT node_id FROM access_in_spaces({query.UserId}, NULL)
            )
            SELECT nodes.id, nodes.kind, nodes.title, nodes.is_private, spaces.name AS space
            FROM nodes
            JOIN visible ON visible.node_id = nodes.id
            JOIN spaces ON spaces.id = nodes.space_id
            LEFT JOIN visible AS above ON above.node_id = nodes.parent_id
            WHERE above.node_id IS NULL
                AND (parent_id IS NOT NULL OR access_to_space({query.UserId}, space_id) = 0)
            """)
            .OrderBy(item => item.Space)
            .ThenBy(item => item.Title)
            .ThenBy(item => item.Id)
            .ToPagedListAsync(query.Page, cancellationToken);
        var listed = await addPlaces.HandleAsync(
            new AddPlacesQuery([.. items.Items.Select(item => new FoundItem(
                item.Id, item.Kind, item.Title, item.IsPrivate, item.Space))]),
            cancellationToken);

        return new PagedList<ListedItem>(listed, items.Page, items.HasMore);
    }

    private record Shared(long Id, NodeKind Kind, string Title, bool IsPrivate, string Space);
}
