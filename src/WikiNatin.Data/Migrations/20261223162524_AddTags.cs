using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "tag_names",
                table: "page_drafts",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.CreateTable(
                name: "tags",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    key = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(name)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tags", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "page_tags",
                columns: table => new
                {
                    node_id = table.Column<long>(type: "bigint", nullable: false),
                    tag_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_page_tags", x => new { x.node_id, x.tag_id });
                    table.ForeignKey(
                        name: "fk_page_tags_nodes_node_id",
                        column: x => x.node_id,
                        principalTable: "nodes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_page_tags_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_page_tags_tag_id",
                table: "page_tags",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "ix_tags_key",
                table: "tags",
                column: "key",
                unique: true);

            // The words of tags (B) count less than the title (A) and more than the text (D). They also have to go when a
            // tag does, so a change of tags fills in the whole row again (fill_page_search_of), as a new version does.
            // For each statement and not each row: a copied section adds many tags at once.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION page_search_words(title text, tags text, plain_text text)
                RETURNS tsvector LANGUAGE plpgsql IMMUTABLE AS $$
                DECLARE
                    first_words tsvector := setweight(to_tsvector('simple', translate(title, '/\<>', '    ')), 'A')
                        || setweight(to_tsvector('simple', translate(coalesce(tags, ''), '/\<>', '    ')), 'B');
                BEGIN
                    RETURN first_words || setweight(to_tsvector('simple', translate(plain_text, '/\<>', '    ')), 'D');
                EXCEPTION WHEN program_limit_exceeded THEN
                    RETURN first_words
                        || setweight(to_tsvector('simple', translate(left(plain_text, 100000), '/\<>', '    ')), 'D');
                END $$;

                CREATE FUNCTION fill_page_search_of(page_id bigint) RETURNS void LANGUAGE plpgsql AS $$
                DECLARE
                    words tsvector;
                BEGIN
                    SELECT page_search_words(title, (
                            SELECT string_agg(tags.name, ' ' ORDER BY tags.key)
                            FROM page_tags JOIN tags ON tags.id = page_tags.tag_id
                            WHERE page_tags.node_id = page_id), plain_text)
                    INTO words
                    FROM page_revisions
                    WHERE node_id = page_id
                    ORDER BY number DESC
                    LIMIT 1;
                    IF words IS NOT NULL THEN
                        INSERT INTO page_search (node_id, search_vector)
                        VALUES (page_id, words)
                        ON CONFLICT (node_id) DO UPDATE SET search_vector = EXCLUDED.search_vector;
                        PERFORM add_search_words(words);
                    END IF;
                END $$;

                CREATE OR REPLACE FUNCTION fill_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NOT EXISTS (SELECT FROM page_revisions WHERE node_id = NEW.node_id AND number > NEW.number) THEN
                        PERFORM fill_page_search_of(NEW.node_id);
                    END IF;
                    RETURN NULL;
                END $$;

                CREATE FUNCTION fill_tagged_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM fill_page_search_of(node_id) FROM (SELECT DISTINCT node_id FROM changed) AS pages;
                    RETURN NULL;
                END $$;

                CREATE TRIGGER fill_page_search_added AFTER INSERT ON page_tags
                REFERENCING NEW TABLE AS changed FOR EACH STATEMENT EXECUTE FUNCTION fill_tagged_page_search();

                CREATE TRIGGER fill_page_search_removed AFTER DELETE ON page_tags
                REFERENCING OLD TABLE AS changed FOR EACH STATEMENT EXECUTE FUNCTION fill_tagged_page_search();

                DROP FUNCTION page_search_words(text, text);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER fill_page_search_added ON page_tags;
                DROP TRIGGER fill_page_search_removed ON page_tags;
                DROP FUNCTION fill_tagged_page_search();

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

                DROP FUNCTION fill_page_search_of(bigint);
                DROP FUNCTION page_search_words(text, text, text);
                """);

            migrationBuilder.DropTable(
                name: "page_tags");

            migrationBuilder.DropTable(
                name: "tags");

            migrationBuilder.DropColumn(
                name: "tag_names",
                table: "page_drafts");
        }
    }
}
