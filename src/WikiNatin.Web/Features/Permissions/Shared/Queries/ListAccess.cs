using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// Who can open a place, and why. UserId is who asks.
public record ListAccessQuery(long UserId, AccessPlace Place);

// Level is the one that counts: the highest of the sources, which are the nearest first. Admin has none, because Admin
// can always do everything. People is how many can sign in with the role.
public record RoleAccess(long RoleId, string RoleName, int People, AccessLevel Level, IReadOnlyList<AccessSource> Sources);

// Where a level was given: on the place itself, on a section or space above it, or in all spaces, which has no name.
// CanManage says whether the user can change it there.
public record AccessSource(
    AccessLevel Level, bool IsHere, long? SpaceId, long? NodeId, string? PlaceName, bool CanManage);

public class ListAccessHandler(WikiDbContext db)
{
    // Admin first, then the highest level. Going up stops at the first private section, the same way as access_to_node
    // in the database.
    public async Task<IReadOnlyList<RoleAccess>> HandleAsync(ListAccessQuery query, CancellationToken cancellationToken)
    {
        var rows = await db.Database.SqlQuery<Row>($"""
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
            spaces_above AS (
                SELECT {query.Place.SpaceId}::bigint AS id, 0 AS steps_up
                UNION ALL
                SELECT space_id, steps_up + 1 FROM path WHERE parent_id IS NULL AND NOT is_private
            ),
            places AS (
                SELECT NULL::bigint AS space_id, id AS node_id, title AS name, steps_up,
                    access_to_node({query.UserId}, id) = {(int)AccessLevel.Manage} AS can_manage
                FROM path
                UNION ALL
                SELECT s.id, NULL, s.name, steps_up, access_to_space({query.UserId}, s.id) = {(int)AccessLevel.Manage}
                FROM spaces_above
                JOIN spaces s ON s.id = spaces_above.id AND s.deleted_at IS NULL
            ),
            sources AS (
                SELECT g.role_id, g.level, p.steps_up, p.space_id, p.node_id, p.name AS place_name, p.can_manage
                FROM places p
                JOIN grants g ON g.space_id = p.space_id OR g.node_id = p.node_id
                UNION ALL
                SELECT id, all_spaces_level, NULL, NULL, NULL, NULL, is_admin({query.UserId})
                FROM roles
                WHERE all_spaces_level > 0 AND EXISTS (SELECT FROM places WHERE space_id IS NOT NULL)
                UNION ALL
                SELECT id, {(int)AccessLevel.Manage}, NULL, NULL, NULL, NULL, false FROM roles WHERE name = {Role.Admin}
            )
            SELECT s.role_id, r.name AS role_name, s.level, s.steps_up, s.space_id, s.node_id, s.place_name, s.can_manage,
                (SELECT count(*)
                    FROM user_roles member
                    JOIN users u ON u.id = member.user_id AND u.disabled_at IS NULL
                    WHERE member.role_id = r.id)::int AS people
            FROM sources s
            JOIN roles r ON r.id = s.role_id
            ORDER BY steps_up NULLS LAST
            """).ToListAsync(cancellationToken);
        return [.. rows
            .GroupBy(row => row.RoleId)
            .Select(role =>
            {
                var first = role.First();
                var sources = first.RoleName == Role.Admin
                    ? []
                    : role.Select(row => new AccessSource(
                        row.Level, row.StepsUp == 0, row.SpaceId, row.NodeId, row.PlaceName, row.CanManage)).ToList();
                return new RoleAccess(role.Key, first.RoleName, first.People, role.Max(row => row.Level), sources);
            })
            .OrderBy(role => role.RoleName != Role.Admin)
            .ThenByDescending(role => role.Level)
            .ThenBy(role => role.RoleName, StringComparer.CurrentCultureIgnoreCase)];
    }

    private record Row(
        long RoleId, string RoleName, AccessLevel Level, int? StepsUp, long? SpaceId, long? NodeId, string? PlaceName,
        bool CanManage, int People);
}
