using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record GetSectionQuery(long Id, long UserId);

public record SectionDetails(
    long Id, long SpaceId, string SpaceName, bool CanViewSpace, long? ParentId, string Title);

public class GetSectionHandler(WikiDbContext db)
{
    // Null when there is no such section, it is deleted, the id is a page, or the user can't view it.
    public Task<SectionDetails?> HandleAsync(GetSectionQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.Id == query.Id
                && node.Kind == NodeKind.Section
                && db.AccessToNode(query.UserId, node.Id) != AccessLevel.None)
            .Select(node => new SectionDetails(
                node.Id,
                node.SpaceId,
                node.Space.Name,
                db.AccessToSpace(query.UserId, node.SpaceId) != AccessLevel.None,
                node.ParentId,
                node.Title))
            .SingleOrDefaultAsync(cancellationToken);
}
