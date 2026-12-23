using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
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
    GetPlaceHandler getPlace,
    GetItemHandler getItem,
    HoldPlaceHandler holdPlace,
    GetPathHandler getPath,
    ListMoveChangesHandler listChanges,
    RecordAuditHandler recordAudit,
    ILogger<MoveItemHandler> logger)
{
    public async Task<MoveItemResult> HandleAsync(MoveItemCommand command, CancellationToken cancellationToken)
    {
        var origin = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.Manage), cancellationToken);
        var item = await getItem.HandleAsync(new GetItemQuery(command.Id, command.UserId), cancellationToken);
        if (item is null)
        {
            return MoveItemResult.ItemNotFound;
        }

        var section = command.SectionId is null
            ? null
            : await getItem.HandleAsync(new GetItemQuery(command.SectionId.Value, command.UserId), cancellationToken);
        if (command.SectionId is not null && section is null)
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        var spaceId = section?.SpaceId ?? command.SpaceId ?? item.SpaceId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Nobody else can change either tree from here on. Without that, two people could each put one section
        // into the other at the same moment, and both would disappear from the space. Always the lowest id first,
        // so two moves in opposite directions don't wait for each other forever.
        foreach (var id in new[] { item.SpaceId, spaceId }.Distinct().Order())
        {
            await db.LockTreeAsync(id, cancellationToken);
        }

        var position = await holdPlace.HandleAsync(
            new HoldPlaceCommand(spaceId, command.SectionId), cancellationToken);
        var to = AccessPlace.ForNew(spaceId, command.SectionId);
        var place = await getPlace.HandleAsync(new GetPlaceQuery(command.UserId, to), cancellationToken);
        if (position is null || place is null)
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        if (!place.CanManage)
        {
            throw new NoAccessException(canView: true);
        }

        var path = await getPath.HandleAsync(new GetPathQuery(command.SectionId, command.UserId), cancellationToken);
        if (path.Any(above => above.Id == command.Id))
        {
            return MoveItemResult.PlaceNotAllowed;
        }

        var from = item.SpaceId;
        item = await getItem.HandleAsync(new GetItemQuery(command.Id, command.UserId), cancellationToken);
        if (item is null)
        {
            return MoveItemResult.ItemNotFound;
        }

        if (item.SpaceId != from)
        {
            return MoveItemResult.PlaceNotAllowed; // Someone else just moved it, so the wrong space is locked.
        }

        if (item.SpaceId == spaceId && item.SectionId == command.SectionId)
        {
            return MoveItemResult.AlreadyThere;
        }

        var changes = await listChanges.HandleAsync(
            new ListMoveChangesQuery(command.UserId, command.Id, to), cancellationToken);
        if (changes.Key != (command.SeenChanges ?? ""))
        {
            return MoveItemResult.NotConfirmed;
        }

        var pathBefore = await getPath.HandleAsync(new GetPathQuery(item.SectionId, command.UserId), cancellationToken);
        await db.Nodes
            .Where(node => node.Id == command.Id)
            .ExecuteUpdateAsync(
                node => node.SetProperty(n => n.ParentId, command.SectionId).SetProperty(n => n.Position, position.Value),
                cancellationToken);
        if (item.SpaceId != spaceId)
        {
            await ChangeSpaceAsync(command.Id, spaceId, cancellationToken);
        }

        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.ItemMoved, origin.Name,
                $"{GetName(origin.SpaceName, pathBefore)} → {GetName(place.SpaceName, path)}"),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} moved item {NodeId} from space {FromId} to space {SpaceId}, section {SectionId}.",
            command.UserId, command.Id, from, spaceId, command.SectionId);
        return MoveItemResult.Moved;
    }

    private static string GetName(string space, IReadOnlyList<PathSection> sections) =>
        string.Join(" › ", sections.Select(section => section.Title).Prepend(space));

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
