using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

public record GetItemQuery(long Id);

// A page or a section, and the section it is in.
public record ItemDetails(long Id, long SpaceId, string SpaceName, long? SectionId, string Title);

public class GetItemHandler(WikiDbContext db)
{
    // Null when it doesn't exist or is deleted.
    public Task<ItemDetails?> HandleAsync(GetItemQuery query, CancellationToken cancellationToken) =>
        db.Nodes
            .Where(node => node.Id == query.Id)
            .Select(node => new ItemDetails(node.Id, node.SpaceId, node.Space.Name, node.ParentId, node.Title))
            .SingleOrDefaultAsync(cancellationToken);
}
