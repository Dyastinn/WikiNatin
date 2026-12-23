using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddActionWords : Migration
    {
        // What people ask for in other words than the page has, such as "inclusion" for "include".
        private const string Groups =
            """
            include inclusion isama
            exclude exclusion
            cancel cancellation kanselahin
            approve approved aprubahan
            submit submission ipasa
            confirm confirmation kumpirmahin
            duplicate double doble
            deduct deduction bawas
            transfer lipat ilipat
            picklist pick-list pl
            gatepass gate-pass
            """;

        // Leaves a group out when one of its words is already in the list, because an Admin may have changed that.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            $"""
            INSERT INTO spelling_variants (words)
            SELECT added.words
            FROM (
                SELECT string_to_array(line, ' ') AS words, position
                FROM regexp_split_to_table('{Groups}', '\s*\n') WITH ORDINALITY AS lines (line, position)
            ) AS added
            WHERE NOT EXISTS (SELECT FROM spelling_variants WHERE spelling_variants.words && added.words)
            ORDER BY added.position;
            """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            $"""
            DELETE FROM spelling_variants
            WHERE array_to_string(words, ' ') IN (SELECT regexp_split_to_table('{Groups}', '\s*\n'));
            """);
    }
}
