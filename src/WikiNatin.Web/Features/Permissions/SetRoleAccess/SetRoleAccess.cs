using Microsoft.EntityFrameworkCore;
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

public class SetRoleAccessHandler(WikiDbContext db, RecordAuditHandler recordAudit, ILogger<SetRoleAccessHandler> logger)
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
            .Select(role => new { role.Name, role.AllSpacesLevel, role.CanCreateSpaces, role.CanManageUsers })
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
        var levels = await GetLevelsAsync(command.RoleId, cancellationToken);
        var details = new List<string>();
        AddChange("All spaces", before.AllSpacesLevel, command.AllSpaces);
        AddChange("Create spaces", before.CanCreateSpaces ? "yes" : "no", command.CanCreateSpaces ? "yes" : "no");
        AddChange("Manage users", before.CanManageUsers ? "yes" : "no", command.CanManageUsers ? "yes" : "no");
        details.AddRange(LevelDifference.Describe(levelsBefore, levels, existing));
        if (details.Count > 0)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.UserId, AuditAction.RoleAccessChanged, before.Name!, string.Join(", ", details)),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "User {UserId} set role {RoleId}: all spaces {AllSpaces}, create spaces {CanCreateSpaces}, "
            + "manage users {CanManageUsers}, spaces {Spaces}.",
            command.UserId, command.RoleId, command.AllSpaces, command.CanCreateSpaces, command.CanManageUsers,
            changes.Select(change => $"{change.Place.SpaceId}: {change.Level}"));
        return ChangeAccessResult.Saved;

        void AddChange<T>(string name, T old, T now)
        {
            if (!Equals(old, now))
            {
                details.Add($"{name}: {old} → {now}");
            }
        }
    }

    // By space.
    private Task<Dictionary<long, AccessLevel>> GetLevelsAsync(long roleId, CancellationToken cancellationToken) =>
        db.Grants
            .Where(grant => grant.RoleId == roleId && grant.SpaceId != null)
            .ToDictionaryAsync(grant => grant.SpaceId!.Value, grant => grant.Level, cancellationToken);
}
