using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Call this inside a transaction, before adding something to a space or section.
// Without BelowId, the new item goes to the end.
public record HoldPlaceCommand(long SpaceId, long? SectionId, long? BelowId = null);

public class HoldPlaceHandler(WikiDbContext db, CheckPlaceHandler checkPlace)
{
    // The position for the new item, or null when the place doesn't exist. The place can't be deleted until the
    // transaction ends. Without this, a page saved while its section is being deleted would stay behind, in a
    // section nobody can open.
    public async Task<int?> HandleAsync(HoldPlaceCommand command, CancellationToken cancellationToken)
    {
        await db.LockTreeAsync(command.SpaceId, cancellationToken);
        if (!await checkPlace.HandleAsync(
            new CheckPlaceQuery(command.SpaceId, command.SectionId), cancellationToken))
        {
            return null;
        }

        var siblings = db.Nodes.Where(
            node => node.SpaceId == command.SpaceId && node.ParentId == command.SectionId);

        // Null when the item is gone or was moved elsewhere. Then the end is good enough.
        var above = command.BelowId is null
            ? null
            : await siblings
                .Where(node => node.Id == command.BelowId)
                .Select(node => (int?)node.Position)
                .SingleOrDefaultAsync(cancellationToken);
        if (above is null)
        {
            var last = await siblings.MaxAsync(node => (int?)node.Position, cancellationToken);
            return (last ?? 0) + 1;
        }

        await siblings
            .Where(node => node.Position > above)
            .ExecuteUpdateAsync(node => node.SetProperty(n => n.Position, n => n.Position + 1), cancellationToken);
        return above + 1;
    }
}
