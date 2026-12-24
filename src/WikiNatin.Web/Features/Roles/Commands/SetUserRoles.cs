using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Roles;

// Gives a user exactly these roles. Call this inside a transaction.
public record SetUserRolesCommand(long UserId, IReadOnlyCollection<long> RoleIds, long ActorId);

public enum SetUserRolesResult
{
    Saved,
    NotFound,

    // This would leave nobody who is Admin and can sign in.
    LastAdmin,

    // Only Admin can change this user, or give one of these roles.
    Refused,
}

public class SetUserRolesHandler(
    WikiDbContext db,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SetUserRolesHandler> logger)
{
    // Roles that were deleted in the meantime are ignored.
    public async Task<SetUserRolesResult> HandleAsync(SetUserRolesCommand command, CancellationToken cancellationToken)
    {
        await db.LockAdminsAsync(cancellationToken);
        var roles = await db.Roles
            .Where(role => command.RoleIds.Contains(role.Id))
            .Select(role => new { role.Id, role.Name })
            .ToListAsync(cancellationToken);
        var given = roles.Select(role => role.Id).ToList();
        if (!await db.IsAdminAsync(command.ActorId, cancellationToken)
            && (await db.ProtectedUserIds().ContainsAsync(command.UserId, cancellationToken)
                || await db.ProtectedRoleIds().AnyAsync(id => given.Contains(id), cancellationToken)))
        {
            return SetUserRolesResult.Refused;
        }

        if (roles.All(role => role.Name != Role.Admin)
            && !await db.HasOtherAdminAsync(command.UserId, cancellationToken))
        {
            return SetUserRolesResult.LastAdmin;
        }

        var before = await db.UserRoles.Where(member => member.UserId == command.UserId).ToListAsync(cancellationToken);
        var added = roles.Where(role => before.All(member => member.RoleId != role.Id)).Select(role => role.Id).ToList();
        var removed = before.Where(member => roles.All(role => role.Id != member.RoleId)).ToList();
        db.UserRoles.RemoveRange(removed);
        db.UserRoles.AddRange(added.Select(id => new IdentityUserRole<long> { UserId = command.UserId, RoleId = id }));
        await db.SaveChangesAsync(cancellationToken);

        if (added.Count + removed.Count > 0)
        {
            logger.LogInformation("Roles of user {UserId}: added {Added}, removed {Removed}, by user {ActorId}.",
                command.UserId, added, removed.Select(member => member.RoleId), command.ActorId);
            var lost = removed.Select(member => member.RoleId).ToList();
            var names = await db.Roles
                .Where(role => lost.Contains(role.Id) || added.Contains(role.Id))
                .OrderBy(role => role.Name)
                .Select(role => new { role.Id, role.Name })
                .ToListAsync(cancellationToken);
            var details = names.Select(role => text[lost.Contains(role.Id) ? "Audit.RoleRemoved" : "Audit.RoleAdded", role.Name!].Value);
            var user = await db.Users.Where(user => user.Id == command.UserId).Select(user => user.Name).SingleAsync(cancellationToken);
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.ActorId, AuditAction.UserRolesChanged, user, string.Join(", ", details)),
                cancellationToken);
        }

        return SetUserRolesResult.Saved;
    }
}
