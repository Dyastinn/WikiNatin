using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

public record ListOtherSpacesQuery(long RoleId);

public record SpaceChoice(long Id, string Name);

public class ListOtherSpacesHandler(WikiDbContext db)
{
    // With more spaces than this, use the Access button of the space.
    private const int Limit = 500;

    // The spaces that weren't given to the role yet. Only for Admin, who can see all of them.
    public async Task<IReadOnlyList<SpaceChoice>> HandleAsync(
        ListOtherSpacesQuery query, CancellationToken cancellationToken) =>
        await db.Spaces
            .Where(space => !db.Grants.Any(grant => grant.SpaceId == space.Id && grant.RoleId == query.RoleId))
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Take(Limit)
            .Select(space => new SpaceChoice(space.Id, space.Name))
            .ToListAsync(cancellationToken);
}
