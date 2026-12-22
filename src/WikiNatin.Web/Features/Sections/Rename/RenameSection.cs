using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record RenameSectionCommand(long Id, string Title);

public class RenameSectionHandler(WikiDbContext db)
{
    // False when there is no such section, it is deleted, or the id is a page.
    public async Task<bool> HandleAsync(RenameSectionCommand command, CancellationToken cancellationToken)
    {
        var title = command.Title.Trim();
        var renamed = await db.Nodes
            .Where(node => node.Id == command.Id && node.Kind == NodeKind.Section)
            .ExecuteUpdateAsync(node => node.SetProperty(n => n.Title, title), cancellationToken);
        return renamed > 0;
    }
}
