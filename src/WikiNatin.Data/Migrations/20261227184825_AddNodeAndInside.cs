using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNodeAndInside : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION node_and_inside(bigint);");
        }
    }
}
