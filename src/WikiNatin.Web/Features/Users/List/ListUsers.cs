using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Users;

public record ListUsersQuery(int Page);

public record UserSummary(long Id, string Name, string Email, bool IsAdmin, bool IsDisabled);

public class ListUsersHandler(WikiDbContext db)
{
    public Task<PagedList<UserSummary>> HandleAsync(ListUsersQuery query, CancellationToken cancellationToken) =>
        db.Users
            .OrderBy(user => user.Name)
            .ThenBy(user => user.Id)
            .Select(user => new UserSummary(
                user.Id,
                user.Name,
                user.Email!,
                db.UserRoles.Any(member => member.UserId == user.Id
                    && db.Roles.Any(role => role.Id == member.RoleId && role.Name == Role.Admin)),
                user.DisabledAt != null))
            .ToPagedListAsync(query.Page, cancellationToken);
}
