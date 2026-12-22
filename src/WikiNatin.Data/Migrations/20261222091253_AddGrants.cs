using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_private",
                table: "nodes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "grants",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<long>(type: "bigint", nullable: false),
                    space_id = table.Column<long>(type: "bigint", nullable: true),
                    node_id = table.Column<long>(type: "bigint", nullable: true),
                    level = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grants", x => x.id);
                    table.CheckConstraint("ck_grants_level", "level BETWEEN 1 AND 3");
                    table.CheckConstraint("ck_grants_one_place", "num_nonnulls(space_id, node_id) = 1");
                    table.ForeignKey(
                        name: "fk_grants_asp_net_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grants_nodes_node_id",
                        column: x => x.node_id,
                        principalTable: "nodes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_grants_spaces_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_grants_node_id",
                table: "grants",
                column: "node_id");

            migrationBuilder.CreateIndex(
                name: "ix_grants_role_id_space_id_node_id",
                table: "grants",
                columns: new[] { "role_id", "space_id", "node_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_grants_space_id",
                table: "grants",
                column: "space_id");

            // The access check (docs/design/permissions.md). The levels are the numbers of AccessLevel.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION is_admin(for_user bigint) RETURNS boolean LANGUAGE sql STABLE AS $$
                    SELECT EXISTS (
                        SELECT FROM user_roles ur
                        JOIN roles r ON r.id = ur.role_id
                        WHERE ur.user_id = for_user AND r.name = 'Admin')
                $$;

                CREATE FUNCTION access_to_space(for_user bigint, for_space bigint) RETURNS integer LANGUAGE sql STABLE AS $$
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
                        ELSE coalesce((
                            SELECT max(g.level) FROM grants g
                            JOIN user_roles ur ON ur.role_id = g.role_id
                            WHERE ur.user_id = for_user
                                AND (g.node_id IN (SELECT id FROM path)
                                    OR g.space_id = (SELECT space_id FROM path WHERE parent_id IS NULL AND NOT is_private))), 0)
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP FUNCTION access_in_spaces(bigint, bigint);
                DROP FUNCTION access_to_node(bigint, bigint);
                DROP FUNCTION access_to_space(bigint, bigint);
                DROP FUNCTION is_admin(bigint);
                """);

            migrationBuilder.DropTable(
                name: "grants");

            migrationBuilder.DropColumn(
                name: "is_private",
                table: "nodes");
        }
    }
}
