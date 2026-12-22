using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Roles;

// Adds one user to a role, or takes them out. Their other roles stay.
public record SetMemberCommand(long RoleId, long UserId, bool IsMember, long ActorId);

public class SetMemberHandler(WikiDbContext db, SetUserRolesHandler setUserRoles)
{
    public async Task<SetUserRolesResult> HandleAsync(SetMemberCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // SetUserRoles takes the same lock. Taking it before reading keeps two changes from undoing each other.
        await db.LockAdminsAsync(cancellationToken);
        if (!await db.Roles.AnyAsync(role => role.Id == command.RoleId, cancellationToken)
            || !await db.Users.AnyAsync(user => user.Id == command.UserId, cancellationToken))
        {
            return SetUserRolesResult.NotFound;
        }

        var roles = await db.UserRoles
            .Where(member => member.UserId == command.UserId && member.RoleId != command.RoleId)
            .Select(member => member.RoleId)
            .ToListAsync(cancellationToken);
        if (command.IsMember)
        {
            roles.Add(command.RoleId);
        }

        var result = await setUserRoles.HandleAsync(
            new SetUserRolesCommand(command.UserId, roles, command.ActorId), cancellationToken);
        if (result == SetUserRolesResult.Saved)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }
}
