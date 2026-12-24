using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRecycleBinSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "recycle_bin_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    keep_days = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recycle_bin_settings", x => x.id);
                    table.CheckConstraint("ck_recycle_bin_settings_only_one", "id = 1");
                });

            migrationBuilder.InsertData(
                table: "recycle_bin_settings",
                columns: new[] { "id", "keep_days" },
                values: new object[] { 1, 90 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recycle_bin_settings");
        }
    }
}
