using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPosition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_nodes_space_id_parent_id_title",
                table: "nodes");

            migrationBuilder.AddColumn<int>(
                name: "position",
                table: "nodes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Everything keeps the order it had: sections first, then pages, by title.
            migrationBuilder.Sql("""
                UPDATE nodes SET position = place.position
                FROM (
                    SELECT id, row_number() OVER (
                        PARTITION BY space_id, parent_id ORDER BY kind DESC, title, id) AS position
                    FROM nodes
                ) AS place
                WHERE place.id = nodes.id
                """);

            migrationBuilder.CreateIndex(
                name: "ix_nodes_space_id_parent_id_position",
                table: "nodes",
                columns: new[] { "space_id", "parent_id", "position" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_nodes_space_id_parent_id_position",
                table: "nodes");

            migrationBuilder.DropColumn(
                name: "position",
                table: "nodes");

            migrationBuilder.CreateIndex(
                name: "ix_nodes_space_id_parent_id_title",
                table: "nodes",
                columns: new[] { "space_id", "parent_id", "title" });
        }
    }
}
