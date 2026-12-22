using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPageSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "page_search",
                columns: table => new
                {
                    node_id = table.Column<long>(type: "bigint", nullable: false),
                    search_vector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_page_search", x => x.node_id);
                    table.ForeignKey(
                        name: "fk_page_search_nodes_node_id",
                        column: x => x.node_id,
                        principalTable: "nodes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_page_search_search_vector",
                table: "page_search",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "gin");

            // page_search_words: a word in the title (A) counts more than one in the text (D). Slashes and < >
            // become spaces, because Postgres reads "user/password" as one word, and skips what is after <script>. A very long text with too many different words doesn't
            // fit. Then only its beginning can be found, because saving a page must never fail on this.
            // fill_page_search: runs after a version of a page is saved. Only the newest one can be found.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION page_search_words(title text, plain_text text)
                RETURNS tsvector LANGUAGE plpgsql IMMUTABLE AS $$
                DECLARE
                    title_words tsvector := setweight(to_tsvector('simple', translate(title, '/\<>', '    ')), 'A');
                BEGIN
                    RETURN title_words || setweight(to_tsvector('simple', translate(plain_text, '/\<>', '    ')), 'D');
                EXCEPTION WHEN program_limit_exceeded THEN
                    RETURN title_words
                        || setweight(to_tsvector('simple', translate(left(plain_text, 100000), '/\<>', '    ')), 'D');
                END $$;

                CREATE FUNCTION fill_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NOT EXISTS (SELECT FROM page_revisions WHERE node_id = NEW.node_id AND number > NEW.number) THEN
                        INSERT INTO page_search (node_id, search_vector)
                        VALUES (NEW.node_id, page_search_words(NEW.title, NEW.plain_text))
                        ON CONFLICT (node_id) DO UPDATE SET search_vector = EXCLUDED.search_vector;
                    END IF;
                    RETURN NULL;
                END $$;

                CREATE TRIGGER fill_page_search AFTER INSERT ON page_revisions
                FOR EACH ROW EXECUTE FUNCTION fill_page_search();

                INSERT INTO page_search (node_id, search_vector)
                SELECT DISTINCT ON (node_id) node_id, page_search_words(title, plain_text)
                FROM page_revisions
                ORDER BY node_id, number DESC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER fill_page_search ON page_revisions;
                DROP FUNCTION fill_page_search();
                DROP FUNCTION page_search_words(text, text);
                """);

            migrationBuilder.DropTable(
                name: "page_search");
        }
    }
}
