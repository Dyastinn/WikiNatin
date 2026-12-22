using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record GetItemQuery(long Id, long UserId);

// A page or a section, and the section it is in.
public record ItemDetails(long Id, long SpaceId, string SpaceName, bool CanViewSpace, long? SectionId, string Title);

public class GetItemHandler(WikiDbContext db)
{
    // Null when it doesn't exist, is deleted, or the user can't view it.
    public Task<ItemDetails?> HandleAsync(GetItemQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.Id == query.Id && db.AccessToNode(query.UserId, node.Id) != AccessLevel.None)
            .Select(node => new ItemDetails(
                node.Id,
                node.SpaceId,
                node.Space.Name,
                db.AccessToSpace(query.UserId, node.SpaceId) != AccessLevel.None,
                node.ParentId,
                node.Title))
            .SingleOrDefaultAsync(cancellationToken);
}
