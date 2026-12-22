using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

public record RenameSectionCommand(long Id, string Title, long UserId);

public class RenameSectionHandler(WikiDbContext db, RequireAccessHandler requireAccess)
{
    // False when there is no such section, it is deleted, or the id is a page.
    public async Task<bool> HandleAsync(RenameSectionCommand command, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.Edit), cancellationToken);
        var title = command.Title.Trim();
        var renamed = await db.Nodes
            .Where(node => node.Id == command.Id && node.Kind == NodeKind.Section)
            .ExecuteUpdateAsync(node => node.SetProperty(n => n.Title, title), cancellationToken);
        return renamed > 0;
    }
}
