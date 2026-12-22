using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// What the page of a role saves. Spaces that aren't in the list stay as they are.
public record SetRoleAccessCommand(
    long UserId,
    long RoleId,
    AccessLevel AllSpaces,
    IReadOnlyList<LevelChoice> Spaces,
    bool CanCreateSpaces,
    bool CanManageUsers);

public class SetRoleAccessHandler(WikiDbContext db, ILogger<SetRoleAccessHandler> logger)
{
    // Only for Admin, who can manage every space, and never loses that here.
    public async Task<ChangeAccessResult> HandleAsync(SetRoleAccessCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAdminsAsync(cancellationToken);
        if (!await db.IsAdminAsync(command.UserId, cancellationToken))
        {
            return ChangeAccessResult.Refused;
        }

        // Admin can already do everything.
        var saved = await db.Roles
            .Where(role => role.Id == command.RoleId && role.Name != Role.Admin)
            .ExecuteUpdateAsync(set => set
                .SetProperty(role => role.AllSpacesLevel, command.AllSpaces)
                .SetProperty(role => role.CanCreateSpaces, command.CanCreateSpaces)
                .SetProperty(role => role.CanManageUsers, command.CanManageUsers), cancellationToken);
        if (saved == 0)
        {
            return ChangeAccessResult.NotFound;
        }

        // Leaves out spaces that were deleted in the meantime.
        var changed = command.Spaces.GetChanged();
        var ids = changed.Select(space => space.Id).ToList();
        var existing = await db.Spaces
            .Where(space => ids.Contains(space.Id)).Select(space => space.Id).ToListAsync(cancellationToken);
        var changes = changed
            .Where(space => existing.Contains(space.Id))
            .Select(space => new GrantChange(command.RoleId, AccessPlace.ForSpace(space.Id), space.Level))
            .ToList();
        await db.SaveGrantsAsync(changes, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "User {UserId} set role {RoleId}: all spaces {AllSpaces}, create spaces {CanCreateSpaces}, "
            + "manage users {CanManageUsers}, spaces {Spaces}.",
            command.UserId, command.RoleId, command.AllSpaces, command.CanCreateSpaces, command.CanManageUsers,
            changes.Select(change => $"{change.Place.SpaceId}: {change.Level}"));
        return ChangeAccessResult.Saved;
    }
}
