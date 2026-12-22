using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record DeletePageCommand(long Id);

public class DeletePageHandler(WikiDbContext db)
{
    // Hides the page but keeps it and its revisions. Returns its space, or null when there is no such page.
    public async Task<long?> HandleAsync(DeletePageCommand command, CancellationToken cancellationToken)
    {
        var node = await db.Nodes.SingleOrDefaultAsync(node => node.Id == command.Id, cancellationToken);
        if (node is null)
        {
            return null;
        }

        node.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return node.SpaceId;
    }
}
