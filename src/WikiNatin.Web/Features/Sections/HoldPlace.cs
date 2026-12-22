using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Call this inside a transaction, before adding something to a space or section.
public record HoldPlaceCommand(long SpaceId, long? SectionId);

public class HoldPlaceHandler(WikiDbContext db, CheckPlaceHandler checkPlace)
{
    // False when the place doesn't exist. Otherwise it can't be deleted until the transaction ends. Without this,
    // a page saved while its section is being deleted would stay behind, in a section nobody can open.
    public async Task<bool> HandleAsync(HoldPlaceCommand command, CancellationToken cancellationToken)
    {
        // Several people can hold a space at the same time, but deleting waits for all of them.
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM spaces WHERE id = {command.SpaceId} FOR SHARE", cancellationToken);

        return await checkPlace.HandleAsync(
            new CheckPlaceQuery(command.SpaceId, command.SectionId), cancellationToken);
    }
}
