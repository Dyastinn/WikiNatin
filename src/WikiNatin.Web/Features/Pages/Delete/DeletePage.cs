using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Pages;

public record DeletePageCommand(long Id, long UserId);

// Where the page was.
public record DeletedPage(long SpaceId, long? SectionId);

public class DeletePageHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, ILogger<DeletePageHandler> logger)
{
    // Hides the page but keeps it and its revisions. Null when there is no such page.
    public async Task<DeletedPage?> HandleAsync(DeletePageCommand command, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.Manage), cancellationToken);
        var node = await db.Nodes.SingleOrDefaultAsync(
            node => node.Id == command.Id && node.Kind == NodeKind.Page, cancellationToken);
        if (node is null)
        {
            return null;
        }

        node.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted page {PageId}.", command.UserId, command.Id);
        return new DeletedPage(node.SpaceId, node.ParentId);
    }
}
