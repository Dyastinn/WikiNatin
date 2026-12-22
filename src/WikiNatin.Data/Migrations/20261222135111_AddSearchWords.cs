using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchWords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:fuzzystrmatch", ",,")
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "search_words",
                columns: table => new
                {
                    word = table.Column<string>(type: "text", nullable: false),
                    letters = table.Column<string>(type: "text", nullable: false, computedColumnSql: "replace(word, '-', '')", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_search_words", x => x.word);
                });

            migrationBuilder.CreateIndex(
                name: "ix_search_words_letters",
                table: "search_words",
                column: "letters")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            // add_search_words: only words of letters, because a number is never a misspelling. Two people who save the
            // same new words at once would wait for each other forever, so with new words, one goes after the other.
            // Words that no page has anymore stay. They find nothing, so that does no harm.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION add_search_words(words tsvector) RETURNS void LANGUAGE plpgsql AS $$
                DECLARE
                    new_words text[] := ARRAY(
                        SELECT lexeme
                        FROM unnest(words)
                        WHERE lexeme ~ '^[[:alpha:]-]+$' AND length(replace(lexeme, '-', '')) BETWEEN 3 AND 52
                            AND NOT EXISTS (SELECT FROM search_words WHERE word = lexeme));
                BEGIN
                    IF cardinality(new_words) > 0 THEN
                        PERFORM pg_advisory_xact_lock(hashtext('search_words'));
                        INSERT INTO search_words (word) SELECT unnest(new_words) ON CONFLICT DO NOTHING;
                    END IF;
                END $$;

                CREATE OR REPLACE FUNCTION fill_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    words tsvector;
                BEGIN
                    IF NOT EXISTS (SELECT FROM page_revisions WHERE node_id = NEW.node_id AND number > NEW.number) THEN
                        words := page_search_words(NEW.title, NEW.plain_text);
                        INSERT INTO page_search (node_id, search_vector)
                        VALUES (NEW.node_id, words)
                        ON CONFLICT (node_id) DO UPDATE SET search_vector = EXCLUDED.search_vector;
                        PERFORM add_search_words(words);
                    END IF;
                    RETURN NULL;
                END $$;

                SELECT add_search_words(search_vector) FROM page_search;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fill_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NOT EXISTS (SELECT FROM page_revisions WHERE node_id = NEW.node_id AND number > NEW.number) THEN
                        INSERT INTO page_search (node_id, search_vector)
                        VALUES (NEW.node_id, page_search_words(NEW.title, NEW.plain_text))
                        ON CONFLICT (node_id) DO UPDATE SET search_vector = EXCLUDED.search_vector;
                    END IF;
                    RETURN NULL;
                END $$;

                DROP FUNCTION add_search_words(tsvector);
                """);

            migrationBuilder.DropTable(
                name: "search_words");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:fuzzystrmatch", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
