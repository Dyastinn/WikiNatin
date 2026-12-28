using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record GetNeighborsQuery(long PageId, long UserId);

// The pages above and below a page in the sidebar. Null where there is none.
public record PageNeighbors(PageNeighbor? Previous, PageNeighbor? Next);

public record PageNeighbor(long Id, string Title);

public class GetNeighborsHandler(WikiDbContext db)
{
    // Only in the same section, or at the top level of the space. Another section is about something else. Pages the user
    // can't view are skipped. The order is the same as in GetTreeHandler.
    public async Task<PageNeighbors> HandleAsync(GetNeighborsQuery query, CancellationToken cancellationToken)
    {
        var page = await db.Nodes
            .Where(node => node.Id == query.PageId)
            .Select(node => new { node.SpaceId, node.ParentId, node.Position })
            .SingleAsync(cancellationToken);
        var pages = db.Nodes.Where(node => node.SpaceId == page.SpaceId && node.ParentId == page.ParentId
            && node.Kind == NodeKind.Page && db.AccessToNode(query.UserId, node.Id) != AccessLevel.None);

        var previous = await pages
            .Where(node => node.Position < page.Position || (node.Position == page.Position && node.Id < query.PageId))
            .OrderByDescending(node => node.Position).ThenByDescending(node => node.Id)
            .Select(node => new PageNeighbor(node.Id, node.Title))
            .FirstOrDefaultAsync(cancellationToken);
        var next = await pages
            .Where(node => node.Position > page.Position || (node.Position == page.Position && node.Id > query.PageId))
            .OrderBy(node => node.Position).ThenBy(node => node.Id)
            .Select(node => new PageNeighbor(node.Id, node.Title))
            .FirstOrDefaultAsync(cancellationToken);
        return new PageNeighbors(previous, next);
    }
}
