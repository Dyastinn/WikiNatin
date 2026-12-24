using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Files;

public record RemoveFilesCommand(long PageId, IReadOnlyCollection<long> FileIds, long UserId);

public class RemoveFilesHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, RecordAuditHandler recordAudit, ILogger<RemoveFilesHandler> logger)
{
    // Takes attachments off this page. Other pages that have them keep them. What isn't an attachment of it is skipped.
    // Call it inside the transaction that saves the page.
    public async Task HandleAsync(RemoveFilesCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.PageId), AccessLevel.Edit), cancellationToken);
        var files = await db.PageFiles
            .Include(file => file.File)
            .Where(file => file.NodeId == command.PageId && command.FileIds.Contains(file.FileId) && !file.IsInText)
            .OrderBy(file => file.FileId)
            .ToListAsync(cancellationToken);
        foreach (var file in files)
        {
            file.DeletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.UserId, AuditAction.FileDeleted, place.FullName, file.File.Name), cancellationToken);
            logger.LogInformation("User {UserId} removed file {FileId} from page {PageId}.",
                command.UserId, file.FileId, command.PageId);
        }
    }
}
