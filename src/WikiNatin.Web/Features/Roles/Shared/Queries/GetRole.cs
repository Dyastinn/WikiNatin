using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

public record GetRoleQuery(long Id);

public record RoleDetails(
    long Id,
    string Name,
    string? Description,
    int MemberCount,
    AccessLevel AllSpacesLevel,
    bool CanCreateSpaces,
    bool CanManageUsers)
{
    // Built in, so it can't be renamed or deleted.
    public bool IsAdmin => Name == Role.Admin;

    // For what a page shows. The handlers check it again with CanChangeRoleAsync.
    public bool CanBeChangedBy(ClaimsPrincipal user) => user.IsAdmin() || !(IsAdmin || CanManageUsers);

    public static Expression<Func<Role, RoleDetails>> From(WikiDbContext db) => role => new RoleDetails(
        role.Id,
        role.Name!,
        role.Description,
        db.UserRoles.Count(member => member.RoleId == role.Id),
        role.AllSpacesLevel,
        role.CanCreateSpaces,
        role.CanManageUsers);
}

public class GetRoleHandler(WikiDbContext db)
{
    // Null when there is no such role.
    public Task<RoleDetails?> HandleAsync(GetRoleQuery query, CancellationToken cancellationToken) =>
        db.Roles
            .Where(role => role.Id == query.Id)
            .Select(RoleDetails.From(db))
            .SingleOrDefaultAsync(cancellationToken);
}
