using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

public record ListGrantsQuery(AccessPlace Place);

public record GrantSummary(long RoleId, string RoleName, string? RoleDescription, AccessLevel Level);

public class ListGrantsHandler(WikiDbContext db)
{
    private const int Limit = 500; // The same as in ListRoleChoices.cs.

    // Only what was given on the place itself, not what comes from above. Checks nothing: the page already checked that
    // the user can manage the place.
    public async Task<IReadOnlyList<GrantSummary>> HandleAsync(
        ListGrantsQuery query, CancellationToken cancellationToken) =>
        await db.Grants
            .Where(grant => grant.SpaceId == query.Place.SpaceId && grant.NodeId == query.Place.NodeId)
            .Join(db.Roles, grant => grant.RoleId, role => role.Id, (grant, role) => new { grant.Level, role.Id, role.Name, role.Description })
            .OrderBy(grant => grant.Name)
            .Take(Limit)
            .Select(grant => new GrantSummary(grant.Id, grant.Name!, grant.Description, grant.Level))
            .ToListAsync(cancellationToken);
}
