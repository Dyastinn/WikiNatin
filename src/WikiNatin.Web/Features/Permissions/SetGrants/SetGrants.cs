using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// Changes the level of these roles in one place. None takes a role away. Either all of it is saved, or nothing.
public record SetGrantsCommand(long UserId, AccessPlace Place, IReadOnlyList<LevelChoice> Roles);

public class SetGrantsHandler(WikiDbContext db, GetPlaceHandler getPlace, ILogger<SetGrantsHandler> logger)
{
    public async Task<ChangeAccessResult> HandleAsync(SetGrantsCommand command, CancellationToken cancellationToken)
    {
        var (userId, place, _) = command;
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

        await db.SaveGrantsAsync([.. changed.Select(role => new GrantChange(role.Id, place, role.Level))], cancellationToken);
        var after = await getPlace.HandleAsync(new GetPlaceQuery(userId, place), cancellationToken);
        if (after is not { CanManage: true })
        {
            return ChangeAccessResult.WouldLoseAccess;
        }

        await transaction.CommitAsync(cancellationToken);
        foreach (var role in changed)
        {
            logger.LogInformation("User {UserId} gave role {RoleId} level {Level} on space {SpaceId} or item {NodeId}.",
                userId, role.Id, role.Level, place.SpaceId, place.NodeId);
        }

        return ChangeAccessResult.Saved;
    }
}
