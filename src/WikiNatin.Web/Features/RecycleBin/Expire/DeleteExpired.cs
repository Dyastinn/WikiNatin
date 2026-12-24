using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.RecycleBin;

// UserId is the Admin who chose a shorter time. Empty when the time was simply over.
public record DeleteExpiredCommand(long? UserId = null);

// Really deletes what was in the bin for too long, with its versions, comments, tags, drafts and access. Its files go with
// the next daily clean-up (DeleteUnusedFiles.cs), unless another page has them too.
public class DeleteExpiredHandler(
    WikiDbContext db, RecordAuditHandler recordAudit, IStringLocalizer text, ILogger<DeleteExpiredHandler> logger)
{
    public async Task HandleAsync(DeleteExpiredCommand command, CancellationToken cancellationToken)
    {
        var days = await db.RecycleBinSettings.Select(settings => settings.KeepDays).SingleAsync(cancellationToken);
        var before = DateTimeOffset.UtcNow.AddDays(-days);
        var spaceIds = await db.Spaces.IgnoreQueryFilters().Where(space => space.DeletedAt < before).Select(space => space.Id)
            .Union(db.Nodes.IgnoreQueryFilters().Where(node => node.DeletedAt < before).Select(node => node.SpaceId))
            .ToListAsync(cancellationToken);
        foreach (var spaceId in spaceIds)
        {
            await DeleteInSpaceAsync(spaceId, before, command.UserId, cancellationToken);
        }
    }

    private async Task DeleteInSpaceAsync(long spaceId, DateTimeOffset before, long? userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Then nobody can restore something from it at the same time.
        await db.LockTreeAsync(spaceId, cancellationToken);
        var space = await db.Spaces.IgnoreQueryFilters()
            .Where(space => space.Id == spaceId)
            .Select(space => new { space.Name, IsExpired = space.DeletedAt < before })
            .SingleOrDefaultAsync(cancellationToken);
        if (space is null)
        {
            return;
        }

        // What is inside something deleted was deleted with it or earlier, so nothing in here is still in use.
        var ids = await db.Nodes.IgnoreQueryFilters()
            .Where(node => node.SpaceId == spaceId && node.DeletedAt < before)
            .Select(node => node.Id)
            .ToListAsync(cancellationToken);
        if (ids.Count == 0 && !space.IsExpired)
        {
            return;
        }

        await db.Grants
            .Where(grant => ids.Contains(grant.NodeId!.Value) || (space.IsExpired && grant.SpaceId == spaceId))
            .ExecuteDeleteAsync(cancellationToken);
        await db.PageDrafts
            .Where(draft => ids.Contains(draft.PageId!.Value) || ids.Contains(draft.SectionId!.Value)
                || (space.IsExpired && draft.SpaceId == spaceId))
            .ExecuteDeleteAsync(cancellationToken);

        // Before the tags, because the database fills in the search words again when a page loses a tag.
        await db.PageRevisions.IgnoreQueryFilters()
            .Where(revision => ids.Contains(revision.NodeId))
            .ExecuteDeleteAsync(cancellationToken);
        await db.Nodes.IgnoreQueryFilters().Where(node => ids.Contains(node.Id)).ExecuteDeleteAsync(cancellationToken);
        if (space.IsExpired)
        {
            await db.Spaces.IgnoreQueryFilters().Where(space => space.Id == spaceId).ExecuteDeleteAsync(cancellationToken);
        }

        // One at a time, as in PutTags.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('search_words'))", cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"DELETE FROM tags WHERE NOT EXISTS (SELECT FROM page_tags WHERE tag_id = tags.id)", cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(userId, AuditAction.ItemsExpired, space.Name, text["Audit.ItemCount", ids.Count]), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation(
            "Deleted {Count} sections and pages of space {SpaceId} from the recycle bin. The space too: {IsSpaceDeleted}.",
            ids.Count, spaceId, space.IsExpired);
    }
}
