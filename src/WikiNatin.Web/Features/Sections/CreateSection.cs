using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Without a parent, the section is at the top level of the space.
public record CreateSectionCommand(long SpaceId, long? ParentId, string Title);

public class CreateSectionHandler(WikiDbContext db, CheckPlaceHandler checkPlace)
{
    // Returns the new id, or null when the space or parent section doesn't exist.
    public async Task<long?> HandleAsync(CreateSectionCommand command, CancellationToken cancellationToken)
    {
        if (!await checkPlace.HandleAsync(new CheckPlaceQuery(command.SpaceId, command.ParentId), cancellationToken))
        {
            return null;
        }

        var node = new Node
        {
            SpaceId = command.SpaceId,
            ParentId = command.ParentId,
            Kind = NodeKind.Section,
            Title = command.Title.Trim(),
        };
        db.Nodes.Add(node);
        await db.SaveChangesAsync(cancellationToken);
        return node.Id;
    }
}
