using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

// Without a parent, the section is at the top level of the space. Without BelowId, it goes to the end.
// UserId is who makes it.
public record CreateSectionCommand(long SpaceId, long? ParentId, string Title, long UserId, long? BelowId = null);

public class CreateSectionHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, HoldPlaceHandler holdPlace)
{
    // Returns the new id, or null when the space or parent section doesn't exist.
    public async Task<long?> HandleAsync(CreateSectionCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var position = await holdPlace.HandleAsync(
            new HoldPlaceCommand(command.SpaceId, command.ParentId, command.BelowId), cancellationToken);
        if (position is null)
        {
            return null;
        }

        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNew(command.SpaceId, command.ParentId), AccessLevel.Edit), cancellationToken);

        var node = new Node
        {
            SpaceId = command.SpaceId,
            ParentId = command.ParentId,
            Kind = NodeKind.Section,
            Title = command.Title.Trim(),
            Position = position.Value,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedById = command.UserId,
        };
        db.Nodes.Add(node);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return node.Id;
    }
}
