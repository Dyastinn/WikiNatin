using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

public record GetPlaceQuery(long UserId, AccessPlace Place);

// Kind is null for a space. SectionId is the section it is in. Level is what the user can do there.
public record PlaceDetails(
    AccessPlace Place,
    string Name,
    NodeKind? Kind,
    bool IsPrivate,
    long SpaceId,
    string SpaceName,
    long? SectionId,
    AccessLevel Level)
{
    public bool CanManage => Level == AccessLevel.Manage;
}

public class GetPlaceHandler(WikiDbContext db)
{
    // Null when it doesn't exist or the user has no access. Nobody can tell which of the two it is.
    public async Task<PlaceDetails?> HandleAsync(GetPlaceQuery query, CancellationToken cancellationToken)
    {
        var place = query.Place;
        var details = place.SpaceId is not null
            ? await db.Spaces
                .Where(space => space.Id == place.SpaceId)
                .Select(space => new PlaceDetails(
                    place, space.Name, null, false, space.Id, space.Name, null, db.AccessToSpace(query.UserId, space.Id)))
                .SingleOrDefaultAsync(cancellationToken)
            : await db.Nodes
                .Where(node => node.Id == place.NodeId)
                .Select(node => new PlaceDetails(
                    place, node.Title, node.Kind, node.IsPrivate, node.SpaceId, node.Space.Name, node.ParentId,
                    db.AccessToNode(query.UserId, node.Id)))
                .SingleOrDefaultAsync(cancellationToken);
        return details?.Level == AccessLevel.None ? null : details;
    }
}
