using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record DeleteUnusedFilesCommand(DateTimeOffset UploadedBefore);

// Really deletes files that someone added to a page and never saved, and pictures a space or person no longer has. A file
// that was ever on a page stays, also when the page is in the recycle bin or the file was taken off it, because older
// versions can still show it (D8). It goes after the last page that had it is deleted for good. A file in a draft stays.
public class DeleteUnusedFilesHandler(WikiDbContext db, FileStore store, ILogger<DeleteUnusedFilesHandler> logger)
{
    private const int BatchSize = 100;

    // Returns how many were deleted.
    public async Task<int> HandleAsync(DeleteUnusedFilesCommand command, CancellationToken cancellationToken)
    {
        var total = 0;
        int deleted;
        do
        {
            deleted = await DeleteBatchAsync(command.UploadedBefore, cancellationToken);
            total += deleted;
        }
        while (deleted == BatchSize);

        logger.LogInformation("Deleted {Count} uploaded files that nothing uses.", total);
        return total;
    }

    private async Task<int> DeleteBatchAsync(DateTimeOffset uploadedBefore, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Locked, so no page can start using them now. Skips one that is being put on a page at this moment.
        var ids = await db.Database.SqlQuery<long>($"""
            SELECT file.id
            FROM files AS file
            WHERE file.created_at < {uploadedBefore}
                AND NOT EXISTS (SELECT FROM page_files WHERE file_id = file.id)
                AND NOT EXISTS (SELECT FROM spaces WHERE picture_id = file.id)
                AND NOT EXISTS (SELECT FROM users WHERE picture_id = file.id)
                AND NOT EXISTS (SELECT FROM page_drafts WHERE html LIKE '%"/files/' || file.id || '"%' OR file.id = ANY (file_ids))
            ORDER BY file.id
            LIMIT {BatchSize}
            FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);

        // Looks again, because a page can have been saved just before the lock.
        var keys = await db.Database.SqlQuery<string>($"""
            DELETE FROM files AS file
            WHERE file.id = ANY ({ids})
                AND NOT EXISTS (SELECT FROM page_files WHERE file_id = file.id)
                AND NOT EXISTS (SELECT FROM spaces WHERE picture_id = file.id)
                AND NOT EXISTS (SELECT FROM users WHERE picture_id = file.id)
            RETURNING file.storage_key
            """).ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Only now, so a file in the database is always on disk.
        foreach (var key in keys)
        {
            try
            {
                store.Delete(key);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogError(error, "Could not delete file {StorageKey} from disk. Nothing uses it anymore.", key);
            }
        }

        return keys.Count;
    }
}
