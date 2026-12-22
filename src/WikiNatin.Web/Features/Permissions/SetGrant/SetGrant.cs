using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// Gives a role this level in a place, instead of the one it had there. None takes it away.
public record SetGrantCommand(long UserId, AccessPlace Place, long RoleId, AccessLevel Level);

public class SetGrantHandler(WikiDbContext db, GetPlaceHandler getPlace, ILogger<SetGrantHandler> logger)
{
    public async Task<ChangeAccessResult> HandleAsync(SetGrantCommand command, CancellationToken cancellationToken)
    {
        var (userId, place, roleId, level) = command;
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
        if (!await db.Roles.AnyAsync(role => role.Id == roleId && role.Name != Role.Admin, cancellationToken))
        {
            return ChangeAccessResult.NotFound;
        }

        if (level == AccessLevel.None)
        {
            await db.Grants
                .Where(grant => grant.RoleId == roleId && grant.SpaceId == place.SpaceId && grant.NodeId == place.NodeId)
                .ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            // One statement, so two people who add the same role at the same moment don't get an error.
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO grants (role_id, space_id, node_id, level)
                VALUES ({roleId}, {place.SpaceId}, {place.NodeId}, {(int)level})
                ON CONFLICT (role_id, space_id, node_id) DO UPDATE SET level = excluded.level
                """,
                cancellationToken);
        }

        var after = await getPlace.HandleAsync(new GetPlaceQuery(userId, place), cancellationToken);
        if (after is not { CanManage: true })
        {
            return ChangeAccessResult.WouldLoseAccess;
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} gave role {RoleId} level {Level} on space {SpaceId} or item {NodeId}.",
            userId, roleId, level, place.SpaceId, place.NodeId);
        return ChangeAccessResult.Saved;
    }
}
