using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// The sections directly in a section, or at the top level of the space, that an item can be moved to.
public record ListPlacesQuery(long SpaceId, long? SectionId, long ItemId, int Page);

public class ListPlacesHandler(WikiDbContext db)
{
    // Leaves out the item itself, because a section can't be moved into itself.
    public Task<PagedList<PathSection>> HandleAsync(ListPlacesQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.SpaceId == query.SpaceId
                && node.ParentId == query.SectionId
                && node.Kind == NodeKind.Section
                && node.Id != query.ItemId)
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => new PathSection(node.Id, node.Title))
            .ToPagedListAsync(query.Page, cancellationToken);
}
