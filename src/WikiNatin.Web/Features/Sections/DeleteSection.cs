using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record DeleteSectionCommand(long Id);

// Where the section was.
public record DeletedSection(long SpaceId, long? ParentId);

public class DeleteSectionHandler(WikiDbContext db, GetSectionHandler getSection)
{
    // Hides the section and everything in it, at every level, but keeps the rows. Null when there is no such section.
    public async Task<DeletedSection?> HandleAsync(DeleteSectionCommand command, CancellationToken cancellationToken)
    {
        var section = await getSection.HandleAsync(new GetSectionQuery(command.Id), cancellationToken);
        if (section is null)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Waits for pages and sections that are being added (HoldPlaceHandler), so they are deleted too.
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM spaces WHERE id = {section.SpaceId} FOR UPDATE", cancellationToken);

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

        await transaction.CommitAsync(cancellationToken);
        return deleted > 0 ? new DeletedSection(section.SpaceId, section.ParentId) : null;
    }
}
