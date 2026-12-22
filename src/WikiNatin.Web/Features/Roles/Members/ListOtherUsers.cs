using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Roles;

public record ListOtherUsersQuery(long RoleId);

public class ListOtherUsersHandler(WikiDbContext db)
{
    // With more people than this, choose the role on the page of the user.
    private const int Limit = 500;

    // Who can be added to the role. Leaves out disabled users.
    public async Task<IReadOnlyList<MemberSummary>> HandleAsync(
        ListOtherUsersQuery query, CancellationToken cancellationToken) =>
        await db.Users
            .Where(user => user.DisabledAt == null
                && !db.UserRoles.Any(member => member.UserId == user.Id && member.RoleId == query.RoleId))
            .OrderBy(user => user.Name)
            .ThenBy(user => user.Id)
            .Take(Limit)
            .Select(user => new MemberSummary(user.Id, user.Name, user.Email!))
            .ToListAsync(cancellationToken);
}
