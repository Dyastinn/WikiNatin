using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Shortcuts;

public record RecordViewCommand(long UserId, long PageId);

public class RecordViewHandler(WikiDbContext db)
{
    // More than the home page shows, because some can be deleted or hidden later.
    private const int MaxKept = 50;

    // Call it only after checking that the user can view the page. Older ones are really deleted, so this never
    // becomes a record of everything someone reads.
    public Task HandleAsync(RecordViewCommand command, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO page_views (user_id, node_id, viewed_at)
            VALUES ({command.UserId}, {command.PageId}, {DateTimeOffset.UtcNow})
            ON CONFLICT (user_id, node_id) DO UPDATE SET viewed_at = excluded.viewed_at;

            DELETE FROM page_views
            WHERE user_id = {command.UserId} AND node_id IN (
                SELECT node_id
                FROM page_views
                WHERE user_id = {command.UserId}
                ORDER BY viewed_at DESC, node_id DESC
                OFFSET {MaxKept}
            );
            """,
            cancellationToken);
}
