using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCommentReplies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "reply_to_id",
                table: "comments",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_comments_reply_to_id",
                table: "comments",
                column: "reply_to_id");

            migrationBuilder.AddForeignKey(
                name: "fk_comments_comments_reply_to_id",
                table: "comments",
                column: "reply_to_id",
                principalTable: "comments",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_comments_comments_reply_to_id",
                table: "comments");

            migrationBuilder.DropIndex(
                name: "ix_comments_reply_to_id",
                table: "comments");

            migrationBuilder.DropColumn(
                name: "reply_to_id",
                table: "comments");
        }
    }
}
