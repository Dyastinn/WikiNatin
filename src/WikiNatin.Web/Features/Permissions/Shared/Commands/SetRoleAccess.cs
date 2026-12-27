using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Permissions;

// What the page of a role saves. Spaces that aren't in the list stay as they are.
public record SetRoleAccessCommand(
    long UserId,
    long RoleId,
    AccessLevel AllSpaces,
    IReadOnlyList<LevelChoice> Spaces,
    bool CanCreateSpaces,
    bool CanManageUsers);

public class SetRoleAccessHandler(
    WikiDbContext db,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SetRoleAccessHandler> logger)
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

        var before = await db.Roles
            .Where(role => role.Id == command.RoleId)
            .Select(role => new RoleBefore(role.Name!, role.AllSpacesLevel, role.CanCreateSpaces, role.CanManageUsers))
            .SingleOrDefaultAsync(cancellationToken);

        // Admin can already do everything.
        var saved = await db.Roles
            .Where(role => role.Id == command.RoleId && role.Name != Role.Admin)
            .ExecuteUpdateAsync(set => set
                .SetProperty(role => role.AllSpacesLevel, command.AllSpaces)
                .SetProperty(role => role.CanCreateSpaces, command.CanCreateSpaces)
                .SetProperty(role => role.CanManageUsers, command.CanManageUsers), cancellationToken);
        if (saved == 0 || before is null)
        {
            return ChangeAccessResult.NotFound;
        }

        // Leaves out spaces that were deleted in the meantime.
        var changed = command.Spaces.GetChanged();
        var ids = changed.Select(space => space.Id).ToList();
        var existing = await db.Spaces
            .Where(space => ids.Contains(space.Id)).ToDictionaryAsync(space => space.Id, space => space.Name, cancellationToken);
        var changes = changed
            .Where(space => existing.ContainsKey(space.Id))
            .Select(space => new GrantChange(command.RoleId, AccessPlace.ForSpace(space.Id), space.Level))
            .ToList();
        var levelsBefore = await GetLevelsAsync(command.RoleId, cancellationToken);
        await db.SaveGrantsAsync(changes, cancellationToken);
        await RecordAsync(command, before, levelsBefore, existing, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation(
            "User {UserId} set role {RoleId}: all spaces {AllSpaces}, create spaces {CanCreateSpaces}, "
            + "manage users {CanManageUsers}, spaces {Spaces}.",
            command.UserId, command.RoleId, command.AllSpaces, command.CanCreateSpaces, command.CanManageUsers,
            changes.Select(change => $"{change.Place.SpaceId}: {change.Level}"));
        return ChangeAccessResult.Saved;
    }

    private async Task RecordAsync(
        SetRoleAccessCommand command, RoleBefore before, Dictionary<long, AccessLevel> levelsBefore,
        Dictionary<long, string> spaceNames, CancellationToken cancellationToken)
    {
        var levels = await GetLevelsAsync(command.RoleId, cancellationToken);
        var changes = new List<string>();
        if (before.AllSpacesLevel != command.AllSpaces)
        {
            changes.Add(LevelDifference.Describe(text["Permissions.AllSpaces"], before.AllSpacesLevel, command.AllSpaces, text));
        }

        if (before.CanCreateSpaces != command.CanCreateSpaces)
        {
            changes.Add(LevelDifference.Describe(text["Roles.CreateSpaces"], before.CanCreateSpaces, command.CanCreateSpaces, text));
        }

        if (before.CanManageUsers != command.CanManageUsers)
        {
            changes.Add(LevelDifference.Describe(text["Roles.ManageUsers"], before.CanManageUsers, command.CanManageUsers, text));
        }

        changes.AddRange(LevelDifference.Describe(levelsBefore, levels, spaceNames, text));
        if (changes.Count > 0)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.UserId, AuditAction.RoleAccessChanged, before.Name, string.Join(", ", changes)),
                cancellationToken);
        }
    }

    // By space.
    private Task<Dictionary<long, AccessLevel>> GetLevelsAsync(long roleId, CancellationToken cancellationToken) =>
        db.Grants
            .Where(grant => grant.RoleId == roleId && grant.SpaceId != null)
            .ToDictionaryAsync(grant => grant.SpaceId!.Value, grant => grant.Level, cancellationToken);

    private record RoleBefore(string Name, AccessLevel AllSpacesLevel, bool CanCreateSpaces, bool CanManageUsers);
}
