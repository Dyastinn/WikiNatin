using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record DeleteSpaceCommand(long Id);

public class DeleteSpaceHandler(WikiDbContext db)
{
    // Hides the space and its pages but keeps their rows. False when it doesn't exist or is already deleted.
    public async Task<bool> HandleAsync(DeleteSpaceCommand command, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var deleted = await db.Spaces
            .Where(space => space.Id == command.Id)
            .ExecuteUpdateAsync(space => space.SetProperty(s => s.DeletedAt, now), cancellationToken);

        // The space is already hidden here, which would hide its pages from this query too.
        await db.Nodes
            .IgnoreQueryFilters()
            .Where(node => node.SpaceId == command.Id && node.DeletedAt == null)
            .ExecuteUpdateAsync(node => node.SetProperty(n => n.DeletedAt, now), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return deleted > 0;
    }
}
