using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Permissions;

public record ListRoleSpacesQuery(long RoleId, int Page);

public record RoleSpace(long Id, string Name, AccessLevel Level);

public class ListRoleSpacesHandler(WikiDbContext db)
{
    // Every space, with what the role was given on it. Only for Admin, who can see all of them.
    public Task<PagedList<RoleSpace>> HandleAsync(ListRoleSpacesQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Select(space => new RoleSpace(
                space.Id,
                space.Name,
                db.Grants.Where(grant => grant.SpaceId == space.Id && grant.RoleId == query.RoleId)
                    .Select(grant => grant.Level).SingleOrDefault()))
            .ToPagedListAsync(query.Page, cancellationToken);
}
