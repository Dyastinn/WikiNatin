using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// Without a section, what is at the top level of the space.
public record ListChildrenQuery(long SpaceId, long? SectionId, int Page);

public record ChildSummary(long Id, NodeKind Kind, string Title);

public class ListChildrenHandler(WikiDbContext db)
{
    // Only direct children: in the order people gave them.
    public Task<PagedList<ChildSummary>> HandleAsync(ListChildrenQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.SpaceId == query.SpaceId && node.ParentId == query.SectionId)
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => new ChildSummary(node.Id, node.Kind, node.Title))
            .ToPagedListAsync(query.Page, cancellationToken);
}
