using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// If there is any place where the user can add something. Without one, a button such as Copy would lead nowhere.
public record CanEditSomewhereQuery(long UserId);

public class CanEditSomewhereHandler(WikiDbContext db)
{
    public Task<bool> HandleAsync(CanEditSomewhereQuery query, CancellationToken cancellationToken) =>
        db.Roles.AnyAsync(
            role => db.UserRoles.Any(member => member.UserId == query.UserId && member.RoleId == role.Id)
                && (role.Name == Role.Admin
                    || role.AllSpacesLevel >= AccessLevel.Edit
                    || db.Grants.Any(grant => grant.RoleId == role.Id && grant.Level >= AccessLevel.Edit)),
            cancellationToken);
}
