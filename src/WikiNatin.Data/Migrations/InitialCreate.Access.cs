using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    // The access check (docs/design/permissions.md). The levels are the numbers of AccessLevel.
    public partial class InitialCreate
    {
        private static void CreateAccessFunctions(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            """
            CREATE FUNCTION is_admin(for_user bigint) RETURNS boolean LANGUAGE sql STABLE AS $$
                SELECT EXISTS (
                    SELECT FROM user_roles ur
                    JOIN roles r ON r.id = ur.role_id
                    WHERE ur.user_id = for_user AND r.name = 'Admin')
            $$;

            -- The highest level any role of the user has in all spaces. 0 without one.
            CREATE FUNCTION all_spaces_level(for_user bigint) RETURNS integer LANGUAGE sql STABLE AS $$
                SELECT coalesce(max(r.all_spaces_level), 0)
                FROM roles r
                JOIN user_roles ur ON ur.role_id = r.id
                WHERE ur.user_id = for_user
            $$;

            CREATE FUNCTION access_to_space(for_user bigint, for_space bigint) RETURNS integer LANGUAGE sql STABLE AS $$
                SELECT CASE
                    WHEN NOT EXISTS (SELECT FROM spaces WHERE id = for_space AND deleted_at IS NULL) THEN 0
                    WHEN is_admin(for_user) THEN 3
                    ELSE greatest(all_spaces_level(for_user), (
                        SELECT max(g.level) FROM grants g
                        JOIN user_roles ur ON ur.role_id = g.role_id
                        WHERE ur.user_id = for_user AND g.space_id = for_space))
                END
            $$;

            -- Goes up from the item, and stops at the first private one. The space only counts when it gets to the top.
            CREATE FUNCTION access_to_node(for_user bigint, for_node bigint) RETURNS integer LANGUAGE sql STABLE AS $$
                WITH RECURSIVE path AS (
                    SELECT id, parent_id, space_id, is_private FROM nodes WHERE id = for_node
                    UNION
                    SELECT above.id, above.parent_id, above.space_id, above.is_private
                    FROM path
                    JOIN nodes above ON above.id = path.parent_id
                    WHERE NOT path.is_private
                )
                SELECT CASE
                    WHEN NOT EXISTS (
                        SELECT FROM nodes n
                        JOIN spaces s ON s.id = n.space_id
                        WHERE n.id = for_node AND n.deleted_at IS NULL AND s.deleted_at IS NULL) THEN 0
                    WHEN is_admin(for_user) THEN 3
                    ELSE greatest(
                        CASE WHEN EXISTS (SELECT FROM path WHERE parent_id IS NULL AND NOT is_private)
                            THEN all_spaces_level(for_user) ELSE 0 END, (
                        SELECT max(g.level) FROM grants g
                        JOIN user_roles ur ON ur.role_id = g.role_id
                        WHERE ur.user_id = for_user
                            AND (g.node_id IN (SELECT id FROM path)
                                OR g.space_id = (SELECT space_id FROM path WHERE parent_id IS NULL AND NOT is_private))))
                END
            $$;

            -- The same answer for every section and page at once: goes down from the top of each space.
            CREATE FUNCTION access_in_spaces(for_user bigint, for_space bigint)
            RETURNS TABLE (node_id bigint, level integer) LANGUAGE sql STABLE AS $$
                WITH RECURSIVE given AS (
                    SELECT g.space_id, g.node_id, max(g.level) AS level
                    FROM grants g
                    JOIN user_roles ur ON ur.role_id = g.role_id
                    WHERE ur.user_id = for_user
                    GROUP BY g.space_id, g.node_id
                ),
                tree AS (
                    SELECT n.id, greatest(
                        CASE WHEN n.is_private THEN 0 ELSE greatest(on_space.level, everywhere.level) END,
                        coalesce(on_node.level, 0)) AS level
                    FROM nodes n
                    JOIN spaces s ON s.id = n.space_id AND s.deleted_at IS NULL
                    CROSS JOIN (SELECT all_spaces_level(for_user) AS level) everywhere
                    LEFT JOIN given on_space ON on_space.space_id = n.space_id
                    LEFT JOIN given on_node ON on_node.node_id = n.id
                    WHERE n.parent_id IS NULL AND n.deleted_at IS NULL AND (for_space IS NULL OR n.space_id = for_space)
                    UNION ALL
                    SELECT n.id, greatest(
                        CASE WHEN n.is_private THEN 0 ELSE tree.level END,
                        coalesce(on_node.level, 0))
                    FROM tree
                    JOIN nodes n ON n.parent_id = tree.id AND n.deleted_at IS NULL
                    LEFT JOIN given on_node ON on_node.node_id = n.id
                )
                SELECT n.id, 3
                FROM nodes n
                JOIN spaces s ON s.id = n.space_id AND s.deleted_at IS NULL
                WHERE is_admin(for_user) AND n.deleted_at IS NULL AND (for_space IS NULL OR n.space_id = for_space)
                UNION ALL
                SELECT tree.id, tree.level FROM tree WHERE tree.level > 0 AND NOT is_admin(for_user)
            $$;

            -- Goes down one level at a time. Leaves nothing out: whoever uses it chooses what counts.
            CREATE FUNCTION node_and_inside(for_node bigint) RETURNS TABLE (node_id bigint) LANGUAGE sql STABLE AS $$
                WITH RECURSIVE inside AS (
                    SELECT id FROM nodes WHERE id = for_node
                    UNION ALL
                    SELECT child.id FROM nodes AS child JOIN inside ON child.parent_id = inside.id
                )
                SELECT id FROM inside
            $$;
            """);
    }
}
