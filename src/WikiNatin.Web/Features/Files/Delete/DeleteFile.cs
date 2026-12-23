using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Files;

public record DeleteFileCommand(long PageId, long FileId, long UserId);

public class DeleteFileHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, RecordAuditHandler recordAudit, ILogger<DeleteFileHandler> logger)
{
    // Takes an attachment off this page. Other pages that have it keep it. False when it isn't on the page.
    public async Task<bool> HandleAsync(DeleteFileCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.PageId), AccessLevel.Edit), cancellationToken);
        var file = await db.PageFiles.Include(file => file.File).SingleOrDefaultAsync(
            file => file.NodeId == command.PageId && file.FileId == command.FileId && !file.IsInText, cancellationToken);
        if (file is null)
        {
            return false;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        file.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.FileDeleted, place.FullName, file.File.Name), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted file {FileId} from page {PageId}.",
            command.UserId, command.FileId, command.PageId);
        return true;
    }
}
