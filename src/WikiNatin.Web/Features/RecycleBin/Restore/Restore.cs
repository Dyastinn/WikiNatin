using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.RecycleBin;

// A space, or a section or page. UserId is the Admin.
public record RestoreCommand(long Id, bool IsSpace, long UserId);

public enum RestoreResult
{
    Space,
    Section,
    Page,

    // It isn't in the bin, or not anymore.
    NotFound,

    // What it was in is deleted too.
    PlaceIsDeleted,
}

public class RestoreHandler(
    WikiDbContext db, RecordAuditHandler recordAudit, IStringLocalizer text, ILogger<RestoreHandler> logger)
{
    // Only for an Admin (Program.cs). Brings it back where it was, with everything that was deleted together with it, and
    // the same access as before. What someone deleted earlier stays in the bin.
    public async Task<RestoreResult> HandleAsync(RestoreCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = command.IsSpace
            ? await RestoreSpaceAsync(command, cancellationToken)
            : await RestoreItemAsync(command, cancellationToken);
        if (result is RestoreResult.Space or RestoreResult.Section or RestoreResult.Page)
        {
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("User {UserId} restored {Kind} {Id}.", command.UserId, result, command.Id);
        }

        return result;
    }

    private async Task<RestoreResult> RestoreSpaceAsync(RestoreCommand command, CancellationToken cancellationToken)
    {
        await db.LockTreeAsync(command.Id, cancellationToken);
        var space = await db.Spaces.IgnoreQueryFilters()
            .Where(space => space.Id == command.Id && space.DeletedAt != null)
            .Select(space => new { space.Name, space.DeletedAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (space is null)
        {
            return RestoreResult.NotFound;
        }

        await db.Spaces.IgnoreQueryFilters().Where(item => item.Id == command.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.DeletedAt, (DateTimeOffset?)null), cancellationToken);
        var count = await db.Nodes.IgnoreQueryFilters()
            .Where(node => node.SpaceId == command.Id && node.DeletedAt == space.DeletedAt)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.DeletedAt, (DateTimeOffset?)null), cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.SpaceRestored, space.Name, text["Audit.ItemCount", count]), cancellationToken);
        return RestoreResult.Space;
    }

    private async Task<RestoreResult> RestoreItemAsync(RestoreCommand command, CancellationToken cancellationToken)
    {
        var place = await db.Nodes.IgnoreQueryFilters()
            .Where(node => node.Id == command.Id)
            .Select(node => (long?)node.SpaceId)
            .SingleOrDefaultAsync(cancellationToken);
        if (place is null)
        {
            return RestoreResult.NotFound;
        }

        // Then nobody can delete or move the place around it until this is done.
        await db.LockTreeAsync(place.Value, cancellationToken);
        var item = await db.Nodes.IgnoreQueryFilters()
            .Where(node => node.Id == command.Id && node.SpaceId == place && node.DeletedAt != null)
            .Select(node => new
            {
                node.Kind,
                node.Title,
                Space = node.Space.Name,
                IsPlaceDeleted = node.Space.DeletedAt != null || (node.Parent != null && node.Parent.DeletedAt != null),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            return RestoreResult.NotFound;
        }

        if (item.IsPlaceDeleted)
        {
            return RestoreResult.PlaceIsDeleted;
        }

        var count = await db.Database.ExecuteSqlAsync($"""
            WITH RECURSIVE restored AS (
                SELECT id, deleted_at
                FROM nodes
                WHERE id = {command.Id}
                UNION ALL
                SELECT child.id, child.deleted_at
                FROM nodes AS child
                JOIN restored ON child.parent_id = restored.id AND child.deleted_at = restored.deleted_at
            )
            UPDATE nodes SET deleted_at = NULL WHERE id IN (SELECT id FROM restored)
            """, cancellationToken);
        var isPage = item.Kind == NodeKind.Page;
        await recordAudit.HandleAsync(
            new RecordAuditCommand(
                command.UserId,
                isPage ? AuditAction.PageRestored : AuditAction.SectionRestored,
                $"{item.Space} › {item.Title}",
                isPage ? "" : text["Audit.ItemCount", count]),
            cancellationToken);
        return isPage ? RestoreResult.Page : RestoreResult.Section;
    }
}
