using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record DeletePageCommand(long Id);

// Where the page was.
public record DeletedPage(long SpaceId, long? SectionId);

public class DeletePageHandler(WikiDbContext db)
{
    // Hides the page but keeps it and its revisions. Null when there is no such page.
    public async Task<DeletedPage?> HandleAsync(DeletePageCommand command, CancellationToken cancellationToken)
    {
        var node = await db.Nodes.SingleOrDefaultAsync(
            node => node.Id == command.Id && node.Kind == NodeKind.Page, cancellationToken);
        if (node is null)
        {
            return null;
        }

        node.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return new DeletedPage(node.SpaceId, node.ParentId);
    }
}
