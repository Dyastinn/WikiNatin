using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Roles;

// IsProtected: only Admin can give it to someone.
public record RoleChoice(long Id, string Name, bool IsProtected);

// What _RoleChecks.cshtml shows: a checkbox for each role.
public record RoleChecks(IReadOnlyList<RoleChoice> Roles, IReadOnlyCollection<long> Chosen);

public class ListRoleChoicesHandler(WikiDbContext db)
{
    private const int Limit = 500;

    // All roles, for choosing the ones of a user. A company has a few dozen.
    public async Task<IReadOnlyList<RoleChoice>> HandleAsync(CancellationToken cancellationToken) =>
        await db.Roles
            .OrderBy(role => role.Name)
            .Take(Limit)
            .Select(role => new RoleChoice(role.Id, role.Name!, role.Name == Role.Admin || role.CanManageUsers))
            .ToListAsync(cancellationToken);
}
