using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Permissions;

// Changes the level of these roles in one place. None takes a role away. IsPrivate stops access from above at a section
// or page, or lets it through again. Null leaves that as it is. Either all of it is saved, or nothing.
public record SetGrantsCommand(
    long UserId, AccessPlace Place, IReadOnlyList<LevelChoice> Roles, bool? IsPrivate = null);

public class SetGrantsHandler(
    WikiDbContext db,
    GetPlaceHandler getPlace,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SetGrantsHandler> logger)
{
    public async Task<ChangeAccessResult> HandleAsync(SetGrantsCommand command, CancellationToken cancellationToken)
    {
        var (userId, place, _, isPrivate) = command;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var before = await getPlace.HandleAsync(new GetPlaceQuery(userId, place), cancellationToken);
        if (before is null)
        {
            return ChangeAccessResult.NotFound;
        }

        if (!before.CanManage)
        {
            return ChangeAccessResult.Refused;
        }

        // Admin can already do everything, so a grant would only confuse.
        var changed = command.Roles.GetChanged();
        var ids = changed.Select(role => role.Id).ToList();
        if (await db.Roles.CountAsync(role => ids.Contains(role.Id) && role.Name != Role.Admin, cancellationToken) != ids.Count)
        {
            return ChangeAccessResult.NotFound;
        }

        var levelsBefore = await GetLevelsAsync(place, cancellationToken);
        await db.SaveGrantsAsync([.. changed.Select(role => new GrantChange(role.Id, place, role.Level))], cancellationToken);
        if (isPrivate is not null && place.NodeId is not null)
        {
            await db.Nodes
                .Where(node => node.Id == place.NodeId)
                .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, isPrivate.Value), cancellationToken);
        }

        var after = await getPlace.HandleAsync(new GetPlaceQuery(userId, place), cancellationToken);
        if (after is not { CanManage: true } && isPrivate == true && place.NodeId is { } nodeId)
        {
            await KeepAccessAsync(userId, nodeId, ids, cancellationToken);
            after = await getPlace.HandleAsync(new GetPlaceQuery(userId, place), cancellationToken);
        }

        if (after is not { CanManage: true })
        {
            return ChangeAccessResult.WouldLoseAccess;
        }

        await RecordAsync(userId, before, after, levelsBefore, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        foreach (var role in changed)
        {
            logger.LogInformation("User {UserId} gave role {RoleId} level {Level} on space {SpaceId} or item {NodeId}.",
                userId, role.Id, role.Level, place.SpaceId, place.NodeId);
        }

        if (isPrivate is not null)
        {
            logger.LogInformation("User {UserId} set item {NodeId} private: {IsPrivate}.", userId, place.NodeId, isPrivate);
        }

        return ChangeAccessResult.Saved;
    }

    private Task<Dictionary<long, AccessLevel>> GetLevelsAsync(AccessPlace place, CancellationToken cancellationToken) =>
        db.Grants
            .Where(grant => grant.SpaceId == place.SpaceId && grant.NodeId == place.NodeId)
            .ToDictionaryAsync(grant => grant.RoleId, grant => grant.Level, cancellationToken);

    // From what is in the database now, so it also has what KeepAccessAsync added.
    private async Task RecordAsync(
        long userId, PlaceDetails before, PlaceDetails after, Dictionary<long, AccessLevel> levelsBefore,
        CancellationToken cancellationToken)
    {
        var levels = await GetLevelsAsync(before.Place, cancellationToken);
        var ids = levels.Keys.Union(levelsBefore.Keys).ToList();
        var names = await db.Roles
            .Where(role => ids.Contains(role.Id))
            .ToDictionaryAsync(role => role.Id, role => role.Name!, cancellationToken);
        var changes = LevelDifference.Describe(levelsBefore, levels, names, text).ToList();
        if (before.IsPrivate != after.IsPrivate)
        {
            changes.Add(LevelDifference.Describe(text["Permissions.Limited"], before.IsPrivate, after.IsPrivate, text));
        }

        if (changes.Count > 0)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(userId, AuditAction.AccessChanged, before.FullName, string.Join(", ", changes)),
                cancellationToken);
        }
    }

    // The user could manage the item through a role with access above it. That role now gets it on the item itself.
    // With several such roles, the one with the fewest people, because the item should be private.
    // Leaves out roles that got another level in the same save, because that was a choice.
    private Task KeepAccessAsync(
        long userId, long nodeId, IReadOnlyCollection<long> changedRoles, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            WITH RECURSIVE path AS (
                SELECT id, parent_id, space_id, false AS is_private FROM nodes WHERE id = {nodeId}
                UNION
                SELECT above.id, above.parent_id, above.space_id, above.is_private
                FROM path
                JOIN nodes above ON above.id = path.parent_id
                WHERE NOT path.is_private
            )
            INSERT INTO grants (role_id, node_id, level)
            SELECT r.id, {nodeId}, {(int)AccessLevel.Manage}
            FROM roles r
            JOIN user_roles mine ON mine.role_id = r.id AND mine.user_id = {userId}
            LEFT JOIN path top ON top.parent_id IS NULL AND NOT top.is_private
            WHERE r.id <> ALL ({changedRoles.ToArray()})
                AND ((top.id IS NOT NULL AND r.all_spaces_level = {(int)AccessLevel.Manage})
                    OR EXISTS (
                        SELECT FROM grants g
                        WHERE g.role_id = r.id
                            AND g.level = {(int)AccessLevel.Manage}
                            AND (g.node_id IN (SELECT id FROM path) OR g.space_id = top.space_id)))
            ORDER BY (SELECT count(*) FROM user_roles member WHERE member.role_id = r.id), r.id
            LIMIT 1
            ON CONFLICT (role_id, space_id, node_id) DO UPDATE SET level = excluded.level
            """,
            cancellationToken);
}
