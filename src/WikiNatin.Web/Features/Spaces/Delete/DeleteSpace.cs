using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Spaces;

public record DeleteSpaceCommand(long Id, long UserId);

public class DeleteSpaceHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, RecordAuditHandler recordAudit, ILogger<DeleteSpaceHandler> logger)
{
    // Hides the space and its pages but keeps their rows. False when it doesn't exist or is already deleted.
    public async Task<bool> HandleAsync(DeleteSpaceCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForSpace(command.Id), AccessLevel.Manage), cancellationToken);
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var deleted = await db.Spaces
            .Where(space => space.Id == command.Id)
            .ExecuteUpdateAsync(space => space.SetProperty(s => s.DeletedAt, now), cancellationToken);

        // The space is already hidden here, which would hide its pages from this query too.
        await db.Nodes
            .IgnoreQueryFilters()
            .Where(node => node.SpaceId == command.Id && node.DeletedAt == null)
            .ExecuteUpdateAsync(node => node.SetProperty(n => n.DeletedAt, now), cancellationToken);

        if (deleted > 0)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.UserId, AuditAction.SpaceDeleted, place.FullName), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted space {SpaceId}.", command.UserId, command.Id);
        return deleted > 0;
    }
}
