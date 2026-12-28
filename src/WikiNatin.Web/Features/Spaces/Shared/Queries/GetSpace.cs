using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record GetSpaceQuery(long Id, long UserId);

public record SpaceSummary(long Id, string Name, string Slug, string? Description, long? PictureId);

public class GetSpaceHandler(WikiDbContext db)
{
    // Null when the space doesn't exist, is deleted, or the user can't view it.
    public Task<SpaceSummary?> HandleAsync(GetSpaceQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .Where(space => space.Id == query.Id && db.AccessToSpace(query.UserId, space.Id) != AccessLevel.None)
            .Select(space => new SpaceSummary(space.Id, space.Name, space.Slug, space.Description, space.PictureId))
            .SingleOrDefaultAsync(cancellationToken);
}
