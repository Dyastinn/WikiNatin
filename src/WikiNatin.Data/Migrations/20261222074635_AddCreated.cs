using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCreated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "spaces",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "created_by_id",
                table: "spaces",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "author_id",
                table: "page_revisions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "nodes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "created_by_id",
                table: "nodes",
                type: "bigint",
                nullable: true);

            // A page was created when it was first saved. For older spaces and sections nobody knows.
            migrationBuilder.Sql("""
                UPDATE nodes SET created_at = page_revisions.created_at
                FROM page_revisions
                WHERE page_revisions.node_id = nodes.id AND page_revisions.number = 1
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "spaces");

            migrationBuilder.DropColumn(
                name: "created_by_id",
                table: "spaces");

            migrationBuilder.DropColumn(
                name: "author_id",
                table: "page_revisions");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "nodes");

            migrationBuilder.DropColumn(
                name: "created_by_id",
                table: "nodes");
        }
    }
}
