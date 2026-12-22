using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record GetSectionQuery(long Id);

public record SectionDetails(long Id, long SpaceId, string SpaceName, long? ParentId, string Title);

public class GetSectionHandler(WikiDbContext db)
{
    // Null when there is no such section, it is deleted, or the id is a page.
    public Task<SectionDetails?> HandleAsync(GetSectionQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.Id == query.Id && node.Kind == NodeKind.Section)
            .Select(node => new SectionDetails(node.Id, node.SpaceId, node.Space.Name, node.ParentId, node.Title))
            .SingleOrDefaultAsync(cancellationToken);
}
