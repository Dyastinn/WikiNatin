using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSpacePicture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "picture_id",
                table: "spaces",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_spaces_picture_id",
                table: "spaces",
                column: "picture_id");

            migrationBuilder.AddForeignKey(
                name: "fk_spaces_files_picture_id",
                table: "spaces",
                column: "picture_id",
                principalTable: "files",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_spaces_files_picture_id",
                table: "spaces");

            migrationBuilder.DropIndex(
                name: "ix_spaces_picture_id",
                table: "spaces");

            migrationBuilder.DropColumn(
                name: "picture_id",
                table: "spaces");
        }
    }
}
