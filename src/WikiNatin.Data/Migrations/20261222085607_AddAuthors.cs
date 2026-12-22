using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_spaces_created_by_id",
                table: "spaces",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_page_revisions_author_id",
                table: "page_revisions",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_nodes_created_by_id",
                table: "nodes",
                column: "created_by_id");

            migrationBuilder.AddForeignKey(
                name: "fk_nodes_users_created_by_id",
                table: "nodes",
                column: "created_by_id",
                principalTable: "users",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_page_revisions_users_author_id",
                table: "page_revisions",
                column: "author_id",
                principalTable: "users",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_spaces_users_created_by_id",
                table: "spaces",
                column: "created_by_id",
                principalTable: "users",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_nodes_users_created_by_id",
                table: "nodes");

            migrationBuilder.DropForeignKey(
                name: "fk_page_revisions_users_author_id",
                table: "page_revisions");

            migrationBuilder.DropForeignKey(
                name: "fk_spaces_users_created_by_id",
                table: "spaces");

            migrationBuilder.DropIndex(
                name: "ix_spaces_created_by_id",
                table: "spaces");

            migrationBuilder.DropIndex(
                name: "ix_page_revisions_author_id",
                table: "page_revisions");

            migrationBuilder.DropIndex(
                name: "ix_nodes_created_by_id",
                table: "nodes");
        }
    }
}
