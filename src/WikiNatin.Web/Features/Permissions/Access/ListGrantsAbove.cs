using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

public record ListGrantsAboveQuery(long UserId, AccessPlace Place);

// Where it was given: SpaceId or NodeId, with its name. Without a name, the role has it in all spaces.
// CanManage says whether the user can change it there.
public record GrantAbove(
    long RoleId, string RoleName, AccessLevel Level, long? SpaceId, long? NodeId, string? PlaceName, bool CanManage);

public class ListGrantsAboveHandler(WikiDbContext db)
{
    private const int Limit = 500; // The same as in ListGrants.cs.

    // Access that was given on something above the place, or in all spaces. Nearest first. Stops at the first private one,
    // the same way as access_to_node in the database.
    public async Task<IReadOnlyList<GrantAbove>> HandleAsync(
        ListGrantsAboveQuery query, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<GrantAbove>($"""
            WITH RECURSIVE path AS (
                SELECT id, title, parent_id, space_id, is_private, 0 AS steps_up
                FROM nodes
                WHERE id = {query.Place.NodeId} AND deleted_at IS NULL
                UNION ALL
                SELECT above.id, above.title, above.parent_id, above.space_id, above.is_private, path.steps_up + 1
                FROM nodes AS above
                JOIN path ON above.id = path.parent_id
                WHERE NOT path.is_private
            ),
            places AS (
                SELECT NULL::bigint AS space_id, id AS node_id, title AS name, steps_up,
                    access_to_node({query.UserId}, id) = {(int)AccessLevel.Manage} AS can_manage
                FROM path
                WHERE steps_up > 0
                UNION ALL
                SELECT s.id, NULL, s.name, path.steps_up + 1,
                    access_to_space({query.UserId}, s.id) = {(int)AccessLevel.Manage}
                FROM path
                JOIN spaces s ON s.id = path.space_id
                WHERE path.parent_id IS NULL AND NOT path.is_private
            )
            SELECT r.id AS role_id, r.name AS role_name, g.level, p.space_id, p.node_id, p.name AS place_name, p.can_manage,
                p.steps_up
            FROM places p
            JOIN grants g ON g.space_id = p.space_id OR g.node_id = p.node_id
            JOIN roles r ON r.id = g.role_id
            UNION ALL
            SELECT r.id, r.name, r.all_spaces_level, NULL, NULL, NULL, is_admin({query.UserId}), NULL
            FROM roles r
            WHERE r.all_spaces_level > 0 AND r.name <> {Role.Admin}
                AND ({query.Place.SpaceId}::bigint IS NOT NULL
                    OR EXISTS (SELECT FROM path WHERE parent_id IS NULL AND NOT is_private))
            ORDER BY steps_up NULLS LAST, role_name
            LIMIT {Limit}
            """).ToListAsync(cancellationToken);
}
