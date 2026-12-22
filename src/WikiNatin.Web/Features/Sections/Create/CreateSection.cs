using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Without a parent, the section is at the top level of the space.
public record CreateSectionCommand(long SpaceId, long? ParentId, string Title);

public class CreateSectionHandler(WikiDbContext db, HoldPlaceHandler holdPlace)
{
    // Returns the new id, or null when the space or parent section doesn't exist.
    public async Task<long?> HandleAsync(CreateSectionCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await holdPlace.HandleAsync(new HoldPlaceCommand(command.SpaceId, command.ParentId), cancellationToken))
        {
            return null;
        }

        var node = new Node
        {
            SpaceId = command.SpaceId,
            ParentId = command.ParentId,
            Kind = NodeKind.Section,
            Title = command.Title.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Nodes.Add(node);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return node.Id;
    }
}
