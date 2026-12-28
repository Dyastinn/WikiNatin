using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// The spaces to choose from when something is moved or copied. With an id, only that one.
public record ListSpaceChoicesQuery(long UserId, long? SpaceId = null, int Page = 1);

public record SpaceChoice(long Id, string Name);

public class ListSpaceChoicesHandler(WikiDbContext db)
{
    // What the user can view, and what has a section they can view (D13).
    public Task<PagedList<SpaceChoice>> HandleAsync(ListSpaceChoicesQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .Where(space => query.SpaceId == null || space.Id == query.SpaceId)
            .Where(space => db.AccessToSpace(query.UserId, space.Id) != AccessLevel.None
                || db.AccessInSpaces(query.UserId, query.SpaceId)
                    .Join(db.Nodes, access => access.NodeId, node => node.Id, (_, node) => node)
                    .Where(node => node.Kind == NodeKind.Section)
                    .Select(node => node.SpaceId)
                    .Contains(space.Id))
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Select(space => new SpaceChoice(space.Id, space.Name))
            .ToPagedListAsync(query.Page, cancellationToken);
}
