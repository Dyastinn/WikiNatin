using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPicture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "picture_id",
                table: "users",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_picture_id",
                table: "users",
                column: "picture_id");

            migrationBuilder.AddForeignKey(
                name: "fk_users_files_picture_id",
                table: "users",
                column: "picture_id",
                principalTable: "files",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_users_files_picture_id",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_users_picture_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "picture_id",
                table: "users");
        }
    }
}
