using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Data;

public static class TagLock
{
    // Lets one person at a time add or remove tags, until the transaction ends. The same lock as add_search_words in the
    // migrations, because with two of them, two people could wait for each other forever.
    public static Task LockTagsAsync(this WikiDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('search_words'))", cancellationToken);
}
