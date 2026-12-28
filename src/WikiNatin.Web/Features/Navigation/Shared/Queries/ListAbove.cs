using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Navigation;

public record ListAboveQuery(IReadOnlyCollection<long> ItemIds);

public class ListAboveHandler(WikiDbContext db)
{
    // The names of the sections each item is in, from the top down. Also of hidden ones, only to be read (D13).
    public async Task<ILookup<long, string>> HandleAsync(ListAboveQuery query, CancellationToken cancellationToken)
    {
        var ids = query.ItemIds.ToArray();

        // Goes up one parent at a time, which LINQ can't do. {...} becomes a SQL parameter.
        return (await db.Database.SqlQuery<SectionAbove>($"""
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
    }

    private record SectionAbove(long ItemId, string Title);
}
