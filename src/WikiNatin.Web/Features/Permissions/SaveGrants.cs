using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// None takes the grant away.
public record GrantChange(long RoleId, AccessPlace Place, AccessLevel Level);

public static class SaveGrants
{
    // Checks nothing. The handlers that use it do. Each role and place can be in the list once.
    public static async Task SaveGrantsAsync(
        this WikiDbContext db, IReadOnlyCollection<GrantChange> changes, CancellationToken cancellationToken)
    {
        var roles = changes.Select(change => change.RoleId).ToArray();
        var spaces = changes.Select(change => change.Place.SpaceId).ToArray();
        var nodes = changes.Select(change => change.Place.NodeId).ToArray();
        var levels = changes.Select(change => (int)change.Level).ToArray();

        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM grants g
            USING unnest({roles}, {spaces}, {nodes}, {levels}) AS change (role_id, space_id, node_id, level)
            WHERE change.level = 0
                AND g.role_id = change.role_id
                AND g.space_id IS NOT DISTINCT FROM change.space_id
                AND g.node_id IS NOT DISTINCT FROM change.node_id
            """,
            cancellationToken);

        // One statement, so two people who add the same role at the same moment don't get an error.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO grants (role_id, space_id, node_id, level)
            SELECT change.role_id, change.space_id, change.node_id, change.level
            FROM unnest({roles}, {spaces}, {nodes}, {levels}) AS change (role_id, space_id, node_id, level)
            WHERE change.level > 0
            ON CONFLICT (role_id, space_id, node_id) DO UPDATE SET level = excluded.level
            """,
            cancellationToken);
    }
}
