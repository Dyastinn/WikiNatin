using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

// Puts a copy of a page or section at the end of another place, or of the same one. Without a section, at the top level
// of SpaceId, or of the item's own space.
public record CopyItemCommand(long Id, string Name, long UserId, long? SectionId = null, long? SpaceId = null);

public enum CopyItemStatus
{
    Copied,
    ItemNotFound,

    // The section or space is gone or hidden from the user, or the section is inside the item itself.
    PlaceNotAllowed,
}

public record CopyItemResult(CopyItemStatus Status, long CopyId = 0);

public class CopyItemHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    GetItemHandler getItem,
    HoldDestinationHandler holdDestination,
    ILogger<CopyItemHandler> logger)
{
    public async Task<CopyItemResult> HandleAsync(CopyItemCommand command, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.View), cancellationToken);
        var item = await getItem.HandleAsync(new GetItemQuery(command.Id, command.UserId), cancellationToken);
        if (item is null)
        {
            return new CopyItemResult(CopyItemStatus.ItemNotFound);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var destination = await holdDestination.HandleAsync(
            new HoldDestinationCommand(item, command.SectionId, command.SpaceId, command.UserId, IsMove: false),
            cancellationToken);
        if (destination is null)
        {
            return new CopyItemResult(CopyItemStatus.PlaceNotAllowed);
        }

        if (!destination.Place.CanEdit)
        {
            throw new NoAccessException(canView: true);
        }

        var copyId = await CopyAsync(command, destination, cancellationToken);
        if (copyId is null)
        {
            return new CopyItemResult(CopyItemStatus.ItemNotFound); // Deleted at this very moment.
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} copied item {NodeId} to item {CopyId} in space {SpaceId}, section {SectionId}.",
            command.UserId, command.Id, copyId, destination.SpaceId, destination.SectionId);
        return new CopyItemResult(CopyItemStatus.Copied, copyId.Value);
    }

    // In one step, so it is a copy of one moment, also of a section with thousands of pages.
    // Private items inside are left out: the copy gets the access of its new place, which would open them to others.
    private async Task<long?> CopyAsync(
        CopyItemCommand command, Destination destination, CancellationToken cancellationToken)
    {
        var name = command.Name.Trim();
        var now = DateTimeOffset.UtcNow;
        var ids = await db.Database.SqlQuery<long>($"""
            WITH RECURSIVE source AS (
                SELECT id, parent_id, kind, title, position
                FROM nodes
                WHERE id = {command.Id} AND deleted_at IS NULL
                UNION ALL
                SELECT child.id, child.parent_id, child.kind, child.title, child.position
                FROM nodes AS child
                JOIN source ON child.parent_id = source.id
                WHERE child.deleted_at IS NULL AND NOT child.is_private
            ),
            numbered AS MATERIALIZED (
                SELECT source.*, nextval(pg_get_serial_sequence('nodes', 'id')) AS new_id FROM source
            ),
            new_nodes AS (
                INSERT INTO nodes (id, space_id, parent_id, kind, title, position, is_private, created_at, created_by_id)
                SELECT
                    item.new_id,
                    {destination.SpaceId},
                    CASE WHEN item.id = {command.Id} THEN {destination.SectionId}::bigint ELSE above.new_id END,
                    item.kind,
                    CASE WHEN item.id = {command.Id} THEN {name} ELSE item.title END,
                    CASE WHEN item.id = {command.Id} THEN {destination.Position} ELSE item.position END,
                    FALSE,
                    {now},
                    {command.UserId}
                FROM numbered AS item
                LEFT JOIN numbered AS above ON above.id = item.parent_id
            ),
            new_revisions AS (
                INSERT INTO page_revisions (node_id, number, title, html, plain_text, created_at, author_id)
                SELECT
                    item.new_id,
                    1,
                    CASE WHEN item.id = {command.Id} THEN {name} ELSE newest.title END,
                    newest.html,
                    newest.plain_text,
                    {now},
                    {command.UserId}
                FROM numbered AS item
                CROSS JOIN LATERAL (
                    SELECT title, html, plain_text
                    FROM page_revisions
                    WHERE node_id = item.id
                    ORDER BY number DESC
                    LIMIT 1
                ) AS newest
            ),
            new_tags AS (
                INSERT INTO page_tags (node_id, tag_id)
                SELECT item.new_id, tag.tag_id
                FROM numbered AS item
                JOIN page_tags AS tag ON tag.node_id = item.id
            ),
            new_files AS (
                INSERT INTO page_files (node_id, file_id, is_in_text, added_at, added_by_id)
                SELECT item.new_id, file.file_id, file.is_in_text, {now}, {command.UserId}
                FROM numbered AS item
                JOIN page_files AS file ON file.node_id = item.id
                WHERE file.deleted_at IS NULL
                    -- An image that only older versions show stays with the original, because the copy starts without them.
                    AND (NOT file.is_in_text OR (
                        SELECT html LIKE '%"/files/' || file.file_id || '"%'
                        FROM page_revisions
                        WHERE node_id = item.id
                        ORDER BY number DESC
                        LIMIT 1
                    ))
            )
            SELECT new_id FROM numbered WHERE id = {command.Id}
            """).ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : ids[0];
    }
}
