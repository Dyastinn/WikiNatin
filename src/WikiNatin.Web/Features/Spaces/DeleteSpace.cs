using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record DeleteSpaceCommand(long Id);

public class DeleteSpaceHandler(WikiDbContext db)
{
    // Hides the space but keeps its row. False when it doesn't exist or is already deleted.
    public async Task<bool> HandleAsync(DeleteSpaceCommand command, CancellationToken cancellationToken)
    {
        var deleted = await db.Spaces
            .Where(space => space.Id == command.Id)
            .ExecuteUpdateAsync(
                space => space.SetProperty(s => s.DeletedAt, DateTimeOffset.UtcNow), cancellationToken);

        return deleted > 0;
    }
}
