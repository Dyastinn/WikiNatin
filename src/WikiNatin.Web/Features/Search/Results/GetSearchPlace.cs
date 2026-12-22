using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

public record GetSearchPlaceQuery(long UserId, long SpaceId);

public class GetSearchPlaceHandler(WikiDbContext db)
{
    // Null when the user can't view the space or anything in it. Someone who can only view one page in it already sees
    // the name of the space above that page (D13).
    public Task<SearchPlace?> HandleAsync(GetSearchPlaceQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .Where(space => space.Id == query.SpaceId
                && (db.AccessToSpace(query.UserId, space.Id) != AccessLevel.None
                    || db.AccessInSpaces(query.UserId, query.SpaceId).Any()))
            .Select(space => new SearchPlace(space.Id, space.Name))
            .SingleOrDefaultAsync(cancellationToken);
}
