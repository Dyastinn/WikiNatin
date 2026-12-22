using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// Stops access from above at a section or page, or lets it through again.
public record SetPrivateCommand(long UserId, long NodeId, bool IsPrivate);

public class SetPrivateHandler(WikiDbContext db, GetPlaceHandler getPlace, ILogger<SetPrivateHandler> logger)
{
    public async Task<ChangeAccessResult> HandleAsync(SetPrivateCommand command, CancellationToken cancellationToken)
    {
        var query = new GetPlaceQuery(command.UserId, AccessPlace.ForNode(command.NodeId));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var before = await getPlace.HandleAsync(query, cancellationToken);
        if (before is null)
        {
            return ChangeAccessResult.NotFound;
        }

        if (!before.CanManage)
        {
            return ChangeAccessResult.Refused;
        }

        await db.Nodes
            .Where(node => node.Id == command.NodeId)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, command.IsPrivate), cancellationToken);

        var after = await getPlace.HandleAsync(query, cancellationToken);
        if (after is not { CanManage: true })
        {
            await KeepAccessAsync(command, cancellationToken);
            after = await getPlace.HandleAsync(query, cancellationToken);
            if (after is not { CanManage: true })
            {
                return ChangeAccessResult.WouldLoseAccess;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} set item {NodeId} private: {IsPrivate}.",
            command.UserId, command.NodeId, command.IsPrivate);
        return ChangeAccessResult.Saved;
    }

    // The user could manage the item through a role with access above it. That role now gets it on the item itself.
    // With several such roles, the one with the fewest people, because the item should be private.
    private Task KeepAccessAsync(SetPrivateCommand command, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            WITH RECURSIVE path AS (
                SELECT id, parent_id, space_id, false AS is_private FROM nodes WHERE id = {command.NodeId}
                UNION
                SELECT above.id, above.parent_id, above.space_id, above.is_private
                FROM path
                JOIN nodes above ON above.id = path.parent_id
                WHERE NOT path.is_private
            )
            INSERT INTO grants (role_id, node_id, level)
            SELECT g.role_id, {command.NodeId}, {(int)AccessLevel.Manage}
            FROM grants g
            JOIN user_roles mine ON mine.role_id = g.role_id AND mine.user_id = {command.UserId}
            WHERE g.level = {(int)AccessLevel.Manage}
                AND (g.node_id IN (SELECT id FROM path)
                    OR g.space_id = (SELECT space_id FROM path WHERE parent_id IS NULL AND NOT is_private))
            ORDER BY (SELECT count(*) FROM user_roles member WHERE member.role_id = g.role_id), g.role_id
            LIMIT 1
            ON CONFLICT (role_id, space_id, node_id) DO UPDATE SET level = excluded.level
            """,
            cancellationToken);
}
