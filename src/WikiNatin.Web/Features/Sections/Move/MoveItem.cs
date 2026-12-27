using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

// Puts a page or section, with everything in it, at the end of another section. Without a section, it goes to the top
// level of SpaceId, or of its own space. SeenChanges is the key of the changes in access that the person was shown.
public record MoveItemCommand(
    long Id, long? SectionId, long UserId, long? SpaceId = null, string? SeenChanges = null);

public enum MoveItemResult
{
    Moved,
    AlreadyThere,
    ItemNotFound,

    // The section or space is gone or hidden from the user, or the section is inside the item itself.
    PlaceNotAllowed,

    // Someone would gain or lose access, and the person hasn't seen that yet. Nothing was changed.
    NotConfirmed,
}

public class MoveItemHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    GetItemHandler getItem,
    HoldDestinationHandler holdDestination,
    GetPathHandler getPath,
    ListMoveChangesHandler listChanges,
    RecordAuditHandler recordAudit,
    ILogger<MoveItemHandler> logger)
{
    public async Task<MoveItemResult> HandleAsync(MoveItemCommand command, CancellationToken cancellationToken)
    {
        var origin = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.Manage), cancellationToken);
        var itemBeforeLock = await getItem.HandleAsync(new GetItemQuery(command.Id, command.UserId), cancellationToken);
        if (itemBeforeLock is null)
        {
            return MoveItemResult.ItemNotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var destination = await holdDestination.HandleAsync(
            new HoldDestinationCommand(itemBeforeLock, command.SectionId, command.SpaceId, command.UserId, IsMove: true),
            cancellationToken);
        if (destination is null)
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        if (!destination.Place.CanManage)
        {
            throw new NoAccessException(canView: true);
        }

        // Read again, because someone else could have moved it before the lock. Then the wrong space is locked.
        var item = await getItem.HandleAsync(new GetItemQuery(command.Id, command.UserId), cancellationToken);
        if (item is null)
        {
            return MoveItemResult.ItemNotFound;
        }

        if (item.SpaceId != itemBeforeLock.SpaceId)
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        if (item.SpaceId == destination.SpaceId && item.SectionId == destination.SectionId)
        {
            return MoveItemResult.AlreadyThere;
        }

        var changes = await listChanges.HandleAsync(
            new ListMoveChangesQuery(command.UserId, item.Id, AccessPlace.ForNew(destination.SpaceId, destination.SectionId)),
            cancellationToken);
        if (changes.Key != (command.SeenChanges ?? ""))
        {
            return MoveItemResult.NotConfirmed;
        }

        var pathBefore = await getPath.HandleAsync(new GetPathQuery(item.SectionId, command.UserId), cancellationToken);
        await MoveAsync(item, destination, cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.ItemMoved, origin.Name,
                $"{GetName(origin.SpaceName, pathBefore)} → {GetName(destination.Place.SpaceName, destination.Path)}"),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} moved item {NodeId} from space {FromId} to space {SpaceId}, section {SectionId}.",
            command.UserId, item.Id, item.SpaceId, destination.SpaceId, destination.SectionId);
        return MoveItemResult.Moved;
    }

    private static string GetName(string space, IReadOnlyList<PathSection> sections) =>
        string.Join(" › ", sections.Select(section => section.Title).Prepend(space));

    private async Task MoveAsync(ItemDetails item, Destination destination, CancellationToken cancellationToken)
    {
        await db.Nodes
            .Where(node => node.Id == item.Id)
            .ExecuteUpdateAsync(
                node => node
                    .SetProperty(n => n.ParentId, destination.SectionId)
                    .SetProperty(n => n.Position, destination.Position),
                cancellationToken);
        if (item.SpaceId != destination.SpaceId)
        {
            await ChangeSpaceAsync(item.Id, destination.SpaceId, cancellationToken);
        }
    }

    // Everything in it goes along, also what is deleted or hidden from the user, and drafts of new pages in it.
    private Task ChangeSpaceAsync(long id, long spaceId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            WITH RECURSIVE moved AS (
                SELECT id FROM nodes WHERE id = {id}
                UNION ALL
                SELECT child.id FROM nodes AS child JOIN moved ON child.parent_id = moved.id
            ),
            drafts AS (
                UPDATE page_drafts SET space_id = {spaceId} WHERE section_id IN (SELECT id FROM moved)
            )
            UPDATE nodes SET space_id = {spaceId} WHERE id IN (SELECT id FROM moved)
            """,
            cancellationToken);
}
