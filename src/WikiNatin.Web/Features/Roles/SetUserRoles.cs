using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Roles;

// Gives a user exactly these roles. Call this inside a transaction.
public record SetUserRolesCommand(long UserId, IReadOnlyCollection<long> RoleIds);

public class SetUserRolesHandler(WikiDbContext db, ILogger<SetUserRolesHandler> logger)
{
    // False when this would leave nobody who is Admin and can sign in. Then nothing changes.
    // Roles that were deleted in the meantime are ignored.
    public async Task<bool> HandleAsync(SetUserRolesCommand command, CancellationToken cancellationToken)
    {
        await db.LockAdminsAsync(cancellationToken);
        var roles = await db.Roles
            .Where(role => command.RoleIds.Contains(role.Id))
            .Select(role => new { role.Id, role.Name })
            .ToListAsync(cancellationToken);
        if (roles.All(role => role.Name != Role.Admin)
            && !await db.HasOtherAdminAsync(command.UserId, cancellationToken))
        {
            return false;
        }

        var before = await db.UserRoles.Where(member => member.UserId == command.UserId).ToListAsync(cancellationToken);
        var added = roles.Where(role => before.All(member => member.RoleId != role.Id)).Select(role => role.Id).ToList();
        var removed = before.Where(member => roles.All(role => role.Id != member.RoleId)).ToList();
        db.UserRoles.RemoveRange(removed);
        db.UserRoles.AddRange(added.Select(id => new IdentityUserRole<long> { UserId = command.UserId, RoleId = id }));
        await db.SaveChangesAsync(cancellationToken);

        if (added.Count + removed.Count > 0)
        {
            logger.LogInformation("Roles of user {UserId}: added {Added}, removed {Removed}.",
                command.UserId, added, removed.Select(member => member.RoleId));
        }

        return true;
    }
}
