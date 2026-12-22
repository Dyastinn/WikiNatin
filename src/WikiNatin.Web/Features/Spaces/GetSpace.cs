using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record GetSpaceQuery(long Id);

public class GetSpaceHandler(WikiDbContext db)
{
    // Null when the space doesn't exist or is deleted.
    public Task<SpaceSummary?> HandleAsync(GetSpaceQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .Where(space => space.Id == query.Id)
            .Select(space => new SpaceSummary(space.Id, space.Name, space.Slug, space.Description))
            .SingleOrDefaultAsync(cancellationToken);
}
