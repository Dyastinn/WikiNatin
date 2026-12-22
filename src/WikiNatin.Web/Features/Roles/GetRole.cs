using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Roles;

public record GetRoleQuery(long Id);

public record RoleDetails(long Id, string Name, int MemberCount)
{
    // Built in, so it can't be renamed or deleted.
    public bool IsAdmin => Name == Role.Admin;
}

public class GetRoleHandler(WikiDbContext db)
{
    // Null when there is no such role.
    public Task<RoleDetails?> HandleAsync(GetRoleQuery query, CancellationToken cancellationToken) =>
        db.Roles
            .Where(role => role.Id == query.Id)
            .Select(role => new RoleDetails(
                role.Id, role.Name!, db.UserRoles.Count(member => member.RoleId == role.Id)))
            .SingleOrDefaultAsync(cancellationToken);
}
