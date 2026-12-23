using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Tags;

// Names come from ReadTagNamesHandler. They are all the tags the page will have.
public record PutTagsCommand(long PageId, IReadOnlyCollection<string> Names, long UserId);

// Changes the tags of a page that is in the database already. Whoever calls this checks access, and does it in the
// transaction that saves the page.
public class PutTagsHandler(WikiDbContext db)
{
    public async Task HandleAsync(PutTagsCommand command, CancellationToken cancellationToken)
    {
        var names = command.Names.ToArray();
        var isSame = await db.Database.SqlQuery<bool>($"""
            SELECT ARRAY(SELECT DISTINCT lower(name) FROM unnest({names}) AS name ORDER BY 1)
                = ARRAY(SELECT key FROM page_tags JOIN tags ON tags.id = tag_id WHERE node_id = {command.PageId} ORDER BY 1) AS "Value"
            """).SingleAsync(cancellationToken);
        if (isSame)
        {
            return;
        }

        // One after the other, so nobody removes a tag as unused while someone else adds it. The same lock as
        // add_search_words in the migrations, because with two of them, two people could wait for each other forever.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('search_words'))", cancellationToken);

        // A tag keeps the name it has. But when all its pages are hidden from this person, it gets theirs: seeing "Layoffs"
        // after typing "layoffs" would tell that there is such a page.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO tags (name)
            SELECT DISTINCT ON (lower(name)) name FROM unnest({names}) AS name
            ON CONFLICT (key) DO UPDATE SET name = excluded.name
            WHERE NOT EXISTS (
                SELECT
                FROM page_tags
                JOIN access_in_spaces({command.UserId}, NULL) AS visible ON visible.node_id = page_tags.node_id
                WHERE page_tags.tag_id = tags.id)
            """, cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO page_tags (node_id, tag_id)
            SELECT {command.PageId}, id FROM tags WHERE key IN (SELECT lower(name) FROM unnest({names}) AS name)
            ON CONFLICT DO NOTHING
            """, cancellationToken);
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM page_tags
            WHERE node_id = {command.PageId}
                AND tag_id NOT IN (SELECT id FROM tags WHERE key IN (SELECT lower(name) FROM unnest({names}) AS name))
            """, cancellationToken);

        // Deleted pages still count, in case they can be brought back one day.
        await db.Database.ExecuteSqlAsync(
            $"DELETE FROM tags WHERE NOT EXISTS (SELECT FROM page_tags WHERE tag_id = tags.id)", cancellationToken);
    }
}
