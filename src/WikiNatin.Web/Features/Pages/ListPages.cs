using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

public record ListPagesQuery(long SpaceId, int Page);

public record PageSummary(long Id, string Title);

public class ListPagesHandler(WikiDbContext db)
{
    public Task<PagedList<PageSummary>> HandleAsync(ListPagesQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.SpaceId == query.SpaceId)
            .OrderBy(node => node.Title)
            .ThenBy(node => node.Id)
            .Select(node => new PageSummary(node.Id, node.Title))
            .ToPagedListAsync(query.Page, cancellationToken);
}
