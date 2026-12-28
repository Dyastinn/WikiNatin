using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Permissions;

// UserId just made this space.
public record GiveCreatorAccessCommand(long UserId, long SpaceId, string SpaceName);

// Otherwise the user couldn't open their own space. The role that let them create it gets manage, unless they can
// manage it already, such as Admin. With several such roles, the one with the fewest people.
public class GiveCreatorAccessHandler(WikiDbContext db, RecordAuditHandler recordAudit, IStringLocalizer text)
{
    // Checks nothing. Call it in the transaction that creates the space, just before the commit.
    // Returns the name of the role, or null when none needed it.
    public async Task<string?> HandleAsync(GiveCreatorAccessCommand command, CancellationToken cancellationToken)
    {
        var role = await db.Roles
            .Where(role => role.CanCreateSpaces
                && db.UserRoles.Any(member => member.RoleId == role.Id && member.UserId == command.UserId)
                && db.AccessToSpace(command.UserId, command.SpaceId) < AccessLevel.Manage)
            .OrderBy(role => db.UserRoles.Count(member => member.RoleId == role.Id))
            .ThenBy(role => role.Id)
            .Select(role => new { role.Id, role.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (role is null)
        {
            return null;
        }

        db.Grants.Add(new Grant { RoleId = role.Id, SpaceId = command.SpaceId, Level = AccessLevel.Manage });
        await db.SaveChangesAsync(cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(
                command.UserId, AuditAction.AccessChanged, command.SpaceName,
                LevelDifference.Describe(role.Name!, AccessLevel.None, AccessLevel.Manage, text)),
            cancellationToken);
        return role.Name;
    }
}
