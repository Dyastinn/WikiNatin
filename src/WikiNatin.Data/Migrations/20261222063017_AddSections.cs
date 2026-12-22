using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_nodes_space_id_title",
                table: "nodes");

            migrationBuilder.AddColumn<int>(
                name: "kind",
                table: "nodes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "parent_id",
                table: "nodes",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_nodes_parent_id",
                table: "nodes",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_nodes_space_id_parent_id_title",
                table: "nodes",
                columns: new[] { "space_id", "parent_id", "title" });

            migrationBuilder.AddForeignKey(
                name: "fk_nodes_nodes_parent_id",
                table: "nodes",
                column: "parent_id",
                principalTable: "nodes",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_nodes_nodes_parent_id",
                table: "nodes");

            migrationBuilder.DropIndex(
                name: "ix_nodes_parent_id",
                table: "nodes");

            migrationBuilder.DropIndex(
                name: "ix_nodes_space_id_parent_id_title",
                table: "nodes");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "nodes");

            migrationBuilder.DropColumn(
                name: "parent_id",
                table: "nodes");

            migrationBuilder.CreateIndex(
                name: "ix_nodes_space_id_title",
                table: "nodes",
                columns: new[] { "space_id", "title" });
        }
    }
}
