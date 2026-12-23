using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "search_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    words = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    found_count = table.Column<int>(type: "integer", nullable: false),
                    searched_on = table.Column<DateOnly>(type: "date", nullable: false),
                    opened_page_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_search_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_search_records_nodes_opened_page_id",
                        column: x => x.opened_page_id,
                        principalTable: "nodes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_search_records_opened_page_id",
                table: "search_records",
                column: "opened_page_id");

            migrationBuilder.CreateIndex(
                name: "ix_search_records_searched_on",
                table: "search_records",
                column: "searched_on");

            migrationBuilder.CreateIndex(
                name: "ix_search_records_words",
                table: "search_records",
                column: "words");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "search_records");
        }
    }
}
