using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

public record ListSharedQuery(long UserId, int Page);

// Above are the names of the space and sections it is in, from the top down.
public record SharedItem(long Id, NodeKind Kind, string Title, bool IsPrivate, IReadOnlyList<string> Above);

public class ListSharedHandler(WikiDbContext db)
{
    // The sections and pages the user can view without being able to view what they are in. No list shows them there,
    // so this is the way in (D13).
    public async Task<PagedList<SharedItem>> HandleAsync(ListSharedQuery query, CancellationToken cancellationToken)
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
        var ids = items.Items.Select(item => item.Id).ToArray();

        // Goes up one parent at a time, which LINQ can't do. {...} becomes a SQL parameter.
        var sections = (await db.Database.SqlQuery<SectionAbove>($"""
            WITH RECURSIVE above AS (
                SELECT id AS item_id, parent_id, NULL::text AS title, 0 AS steps_up
                FROM nodes
                WHERE id = ANY ({ids})
                UNION ALL
                SELECT above.item_id, parent.parent_id, parent.title, above.steps_up + 1
                FROM above
                JOIN nodes AS parent ON parent.id = above.parent_id
            )
            SELECT item_id, title FROM above WHERE steps_up > 0 ORDER BY steps_up DESC
            """).ToListAsync(cancellationToken)).ToLookup(section => section.ItemId, section => section.Title);
        return new PagedList<SharedItem>(
            [.. items.Items.Select(item => new SharedItem(
                item.Id, item.Kind, item.Title, item.IsPrivate, [item.Space, .. sections[item.Id]]))],
            items.Page,
            items.HasMore);
    }

    private record Shared(long Id, NodeKind Kind, string Title, bool IsPrivate, string Space);

    private record SectionAbove(long ItemId, string Title);
}
