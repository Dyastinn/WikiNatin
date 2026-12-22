using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Data;

public static class TreeLock
{
    // Only one person at a time adds, moves or deletes something in a space. Others wait a moment.
    // Call this inside a transaction, before reading what is in the space. The lock ends with the transaction.
    public static Task LockTreeAsync(this WikiDbContext db, long spaceId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM spaces WHERE id = {spaceId} FOR UPDATE", cancellationToken);
}
