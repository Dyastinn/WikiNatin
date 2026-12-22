using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "all_spaces_level",
                table: "roles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "can_create_spaces",
                table: "roles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "can_manage_users",
                table: "roles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "roles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_all_spaces_level",
                table: "roles",
                sql: "all_spaces_level BETWEEN 0 AND 3");

            // The functions of AddGrants, now also with the level in all spaces. Something private stops that too.
            migrationBuilder.Sql(
                """
                -- The highest level any role of the user has in all spaces. 0 without one.
                CREATE FUNCTION all_spaces_level(for_user bigint) RETURNS integer LANGUAGE sql STABLE AS $$
                    SELECT coalesce(max(r.all_spaces_level), 0)
                    FROM roles r
                    JOIN user_roles ur ON ur.role_id = r.id
                    WHERE ur.user_id = for_user
                $$;

                CREATE OR REPLACE FUNCTION access_to_space(for_user bigint, for_space bigint) RETURNS integer LANGUAGE sql STABLE AS $$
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
                CREATE OR REPLACE FUNCTION access_to_node(for_user bigint, for_node bigint) RETURNS integer LANGUAGE sql STABLE AS $$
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
                CREATE OR REPLACE FUNCTION access_in_spaces(for_user bigint, for_space bigint)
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Back to the functions of AddGrants.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION access_to_space(for_user bigint, for_space bigint) RETURNS integer LANGUAGE sql STABLE AS $$
                    SELECT CASE
                        WHEN NOT EXISTS (SELECT FROM spaces WHERE id = for_space AND deleted_at IS NULL) THEN 0
                        WHEN is_admin(for_user) THEN 3
                        ELSE coalesce((
                            SELECT max(g.level) FROM grants g
                            JOIN user_roles ur ON ur.role_id = g.role_id
                            WHERE ur.user_id = for_user AND g.space_id = for_space), 0)
                    END
                $$;

                -- Goes up from the item, and stops at the first private one. The space only counts when it gets to the top.
                CREATE OR REPLACE FUNCTION access_to_node(for_user bigint, for_node bigint) RETURNS integer LANGUAGE sql STABLE AS $$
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
                        ELSE coalesce((
                            SELECT max(g.level) FROM grants g
                            JOIN user_roles ur ON ur.role_id = g.role_id
                            WHERE ur.user_id = for_user
                                AND (g.node_id IN (SELECT id FROM path)
                                    OR g.space_id = (SELECT space_id FROM path WHERE parent_id IS NULL AND NOT is_private))), 0)
                    END
                $$;

                -- The same answer for every section and page at once: goes down from the top of each space.
                CREATE OR REPLACE FUNCTION access_in_spaces(for_user bigint, for_space bigint)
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
                            CASE WHEN n.is_private THEN 0 ELSE coalesce(on_space.level, 0) END,
                            coalesce(on_node.level, 0)) AS level
                        FROM nodes n
                        JOIN spaces s ON s.id = n.space_id AND s.deleted_at IS NULL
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

                DROP FUNCTION all_spaces_level(bigint);
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_all_spaces_level",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "all_spaces_level",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "can_create_spaces",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "can_manage_users",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "description",
                table: "roles");
        }
    }
}
