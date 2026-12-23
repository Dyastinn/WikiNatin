using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

public record DeleteSectionCommand(long Id, long UserId);

// Where the section was.
public record DeletedSection(long SpaceId, long? ParentId);

public class DeleteSectionHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    GetSectionHandler getSection,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<DeleteSectionHandler> logger)
{
    // Hides the section and everything in it, at every level, but keeps the rows. Null when there is no such section.
    public async Task<DeletedSection?> HandleAsync(DeleteSectionCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.Manage), cancellationToken);
        var section = await getSection.HandleAsync(new GetSectionQuery(command.Id, command.UserId), cancellationToken);
        if (section is null)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Waits for pages and sections that are being added (HoldPlaceHandler), so they are deleted too.
        await db.LockTreeAsync(section.SpaceId, cancellationToken);

        var deleted = await db.Database.ExecuteSqlAsync($"""
            WITH RECURSIVE doomed AS (
                SELECT id
                FROM nodes
                WHERE id = {command.Id} AND deleted_at IS NULL
                UNION ALL
                SELECT child.id
                FROM nodes AS child
                JOIN doomed ON child.parent_id = doomed.id
                WHERE child.deleted_at IS NULL
            )
            UPDATE nodes SET deleted_at = {DateTimeOffset.UtcNow} WHERE id IN (SELECT id FROM doomed)
            """, cancellationToken);

        if (deleted > 0)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.UserId, AuditAction.SectionDeleted, place.FullName, text["Audit.ItemCount", deleted]),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted section {SectionId}.", command.UserId, command.Id);
        return deleted > 0 ? new DeletedSection(section.SpaceId, section.ParentId) : null;
    }
}
