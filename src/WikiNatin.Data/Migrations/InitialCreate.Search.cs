using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    // What the search looks in, filled by the database itself (docs/design/search.md).
    public partial class InitialCreate
    {
        private static void CreateSearchFunctions(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            """
            -- A word in the title (A) counts more than a tag (B), and that more than one in the text (D). Slashes and < >
            -- become spaces, because Postgres reads "user/password" as one word, and skips what is after <script>. A very
            -- long text with too many different words doesn't fit. Then only its beginning can be found, because saving a
            -- page must never fail on this.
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

            -- The words that a misspelled one is compared with. Only words of letters, because a number is never a
            -- misspelling. Two people who save the same new words at once would wait for each other forever, so with new
            -- words, one goes after the other. Words that no page has anymore stay. They find nothing, so that does no harm.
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

            -- Reads the newest version of a page and its tags again.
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

            -- Runs after a version of a page is saved. Only the newest one can be found.
            CREATE FUNCTION fill_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NOT EXISTS (SELECT FROM page_revisions WHERE node_id = NEW.node_id AND number > NEW.number) THEN
                    PERFORM fill_page_search_of(NEW.node_id);
                END IF;
                RETURN NULL;
            END $$;

            -- Runs after pages get or lose tags.
            CREATE FUNCTION fill_tagged_page_search() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM fill_page_search_of(node_id) FROM (SELECT DISTINCT node_id FROM changed) AS pages;
                RETURN NULL;
            END $$;

            CREATE TRIGGER fill_page_search AFTER INSERT ON page_revisions
            FOR EACH ROW EXECUTE FUNCTION fill_page_search();

            CREATE TRIGGER fill_page_search_added AFTER INSERT ON page_tags
            REFERENCING NEW TABLE AS changed FOR EACH STATEMENT EXECUTE FUNCTION fill_tagged_page_search();

            CREATE TRIGGER fill_page_search_removed AFTER DELETE ON page_tags
            REFERENCING OLD TABLE AS changed FOR EACH STATEMENT EXECUTE FUNCTION fill_tagged_page_search();
            """);
    }
}
