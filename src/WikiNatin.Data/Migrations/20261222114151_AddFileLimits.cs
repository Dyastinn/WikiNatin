using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFileLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "file_limits",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    max_megabytes = table.Column<int>(type: "integer", nullable: false),
                    max_files = table.Column<int>(type: "integer", nullable: false),
                    types = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_file_limits", x => x.id);
                    table.CheckConstraint("ck_file_limits_only_one", "id = 1");
                });

            migrationBuilder.InsertData(
                table: "file_limits",
                columns: new[] { "id", "max_files", "max_megabytes", "types" },
                values: new object[] { 1, 100, 20, "png jpg jpeg gif webp pdf docx xlsx pptx odt ods odp txt md csv log zip 7z" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "file_limits");
        }
    }
}
