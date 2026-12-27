using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

// Page is the page of the results, from 1. Without a space, it searches all of them.
public record SearchPagesQuery(long UserId, string? Text, int Page, long? SpaceId = null);

// Above are the names of the space and sections it is in, from the top down. TitleParts and Snippet have the found words
// marked. TagParts are the tags of the page, empty when no word was found in them. Snippet is the text around the words.
public record SearchResult(
    long Id,
    string Title,
    bool IsPrivate,
    IReadOnlyList<string> Above,
    IReadOnlyList<TextPart> TitleParts,
    IReadOnlyList<TextPart> TagParts,
    IReadOnlyList<TextPart> Snippet);

// Without HasAllWords, no page has all the words, and these have most of them.
public record SearchResults(CountedList<SearchResult> Pages, bool HasAllWords);

public partial class SearchPagesHandler(WikiDbContext db, SearchWordsReader readWords, ListAboveHandler listAbove)
{
    public const int PageSize = 20;
    public const int MaxLength = 200;
    private const int LastPage = 10_000;

    // Reading a whole long page again only for its snippet would make the search slow.
    private const int SnippetLength = 100_000;

    // A page with fewer of the words than this share of what the best page has isn't shown.
    private const double MinShareOfBest = 0.5;

    // The pages with all the words, in their newest title or text. "Words in quotes" must follow each other, -word
    // leaves pages out, and "or" finds either. A word in the title counts more than any number in the text, with
    // tags in between, and a word as it was typed more than one that looks like it. When no page has all of them, the
    // pages with most of them.
    public async Task<SearchResults> HandleAsync(SearchPagesQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Clamp(query.Page, 1, LastPage);
        Matches? matches;
        try
        {
            matches = await FindAsync(query, page, cancellationToken);
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.ProgramLimitExceeded)
        {
            matches = null; // Such as 200 dashes: each one says to leave out what is after it.
        }

        if (matches is null or { Pages.Count: 0 })
        {
            // Too far, for example in an old link. The first page again.
            return page > 1
                ? await HandleAsync(query with { Page = 1 }, cancellationToken)
                : new SearchResults(new CountedList<SearchResult>([], 1, PageSize, 0), HasAllWords: true);
        }

        var sections = await listAbove.HandleAsync(
            new ListAboveQuery([.. matches.Pages.Select(item => item.Id)]), cancellationToken);
        var results = matches.Pages.Select(item => new SearchResult(
            item.Id,
            item.Title,
            item.IsPrivate,
            [item.Space, .. sections[item.Id]],
            Headline.Read(item.MarkedTitle),
            ReadTags(item.MarkedTags),
            Headline.Read(item.Snippet)));
        return new SearchResults(
            new CountedList<SearchResult>([.. results], page, PageSize, matches.Total), matches.HasAllWords);
    }

    // Null when nothing was found.
    private async Task<Matches?> FindAsync(SearchPagesQuery query, int page, CancellationToken cancellationToken)
    {
        var words = await readWords.ReadAsync(Clean(query.Text), cancellationToken);
        if (words is null)
        {
            return null;
        }

        var hits = await FindAllAsync(query, words, page, cancellationToken);
        if (hits.Count > 0)
        {
            return new Matches(await ReadAsync(hits, words.All, cancellationToken), hits[0].Total, HasAllWords: true);
        }

        if (page > 1 || words.Pieces.Count == 1)
        {
            return null;
        }

        hits = await FindMostAsync(query, words, cancellationToken);
        return hits.Count == 0
            ? null
            : new Matches(
                await ReadAsync(hits, string.Join(" | ", words.Pieces), cancellationToken), hits[0].Total, HasAllWords: false);
    }

    // Leaves out what the user can't view before counting, so not even the number says that it exists.
    private Task<List<Hit>> FindAllAsync(
        SearchPagesQuery query, SearchedWords searched, int page, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<Hit>($"""
            WITH visible AS MATERIALIZED (
                SELECT node_id FROM access_in_spaces({query.UserId}, {query.SpaceId})
            )
            SELECT nodes.id, (count(*) OVER ())::int AS total
            FROM (SELECT {searched.Exact}::tsquery AS exact, {searched.All}::tsquery AS words) AS searched
            JOIN page_search ON page_search.search_vector @@ words
            JOIN visible ON visible.node_id = page_search.node_id
            JOIN nodes ON nodes.id = page_search.node_id
            ORDER BY 4 * ts_rank(page_search.search_vector, exact) + ts_rank(page_search.search_vector, words) DESC,
                nodes.title, nodes.id
            LIMIT {PageSize} OFFSET {(page - 1) * PageSize}
            """).ToListAsync(cancellationToken);

    // A word that few pages have says more than one such as "the", so it counts more. Twice as much in a title,
    // and one and a half times in a tag.
    // Only the first results: further down they have less and less to do with the search.
    private Task<List<Hit>> FindMostAsync(
        SearchPagesQuery query, SearchedWords searched, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<Hit>($"""
            WITH visible AS MATERIALIZED (
                SELECT node_id FROM access_in_spaces({query.UserId}, {query.SpaceId})
            ),
            matches AS (
                SELECT page_search.node_id,
                    CASE WHEN ts_filter(page_search.search_vector, ARRAY['a'::"char"]) @@ typed.words THEN 2::float8
                        WHEN ts_filter(page_search.search_vector, ARRAY['b'::"char"]) @@ typed.words THEN 1.5 ELSE 1 END AS place,
                    count(*) OVER (PARTITION BY typed.position) AS pages
                FROM unnest({searched.Pieces.ToArray()}) WITH ORDINALITY AS pieces (piece, position)
                CROSS JOIN LATERAL (SELECT piece::tsquery AS words, position) AS typed
                JOIN page_search ON page_search.search_vector @@ typed.words
                JOIN visible ON visible.node_id = page_search.node_id
                WHERE page_search.search_vector @@ {searched.LeftOut}::tsquery OR {searched.LeftOut} = ''
            ),
            scores AS (
                SELECT node_id, sum(place * ln(((SELECT count(*) FROM visible) + 1)::float8 / pages)) AS score
                FROM matches
                GROUP BY node_id
            )
            SELECT best.id, (count(*) OVER ())::int AS total
            FROM (
                SELECT nodes.id, nodes.title, scores.score, max(scores.score) OVER () AS highest
                FROM scores
                JOIN nodes ON nodes.id = scores.node_id
                ORDER BY scores.score DESC, nodes.title, nodes.id
                LIMIT {PageSize}
            ) AS best
            WHERE best.score >= {MinShareOfBest} * best.highest
            ORDER BY best.score DESC, best.title, best.id
            """).ToListAsync(cancellationToken);

    // Marking the words is slow, so that is only done for the results on this page.
    private async Task<List<Found>> ReadAsync(List<Hit> hits, string words, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<Found>($"""
            SELECT nodes.id, nodes.title, nodes.is_private, spaces.name AS space,
                ts_headline('simple', translate(nodes.title, {Headline.Real}, {Headline.Hidden}), {words}::tsquery,
                    {Headline.TitleOptions}) AS marked_title,
                ts_headline('simple', translate(tagged.names, {Headline.Real}, {Headline.Hidden}), {words}::tsquery,
                    {Headline.TitleOptions}) AS marked_tags,
                ts_headline('simple', translate(newest.text, {Headline.Real}, {Headline.Hidden}), {words}::tsquery,
                    {Headline.TextOptions}) AS snippet
            FROM unnest({hits.Select(hit => hit.Id).ToArray()}) WITH ORDINALITY AS hits (id, position)
            JOIN nodes ON nodes.id = hits.id
            JOIN spaces ON spaces.id = nodes.space_id
            CROSS JOIN LATERAL (
                SELECT left(plain_text, {SnippetLength}) AS text
                FROM page_revisions
                WHERE node_id = nodes.id
                ORDER BY number DESC
                LIMIT 1
            ) AS newest
            CROSS JOIN LATERAL (
                SELECT string_agg(tags.name, ' · ' ORDER BY tags.key) AS names
                FROM page_tags
                JOIN tags ON tags.id = page_tags.tag_id
                WHERE page_tags.node_id = nodes.id
            ) AS tagged
            ORDER BY hits.position
            """).ToListAsync(cancellationToken);

    private static IReadOnlyList<TextPart> ReadTags(string? marked)
    {
        var parts = Headline.Read(marked ?? "");
        return parts.Any(part => part.IsMatch) ? parts : [];
    }

    // Postgres refuses a null character. Slashes and < > become spaces, as in the pages (page_search_words in the
    // migrations).
    private static string Clean(string? text) => ShortText.Cut(Separators().Replace(text ?? "", " ").Trim(), MaxLength);

    [GeneratedRegex(@"[\0/\\<>]")]
    private static partial Regex Separators();

    // Pages are the results on one page of the list, and Total is how many there are in all of it.
    private record Matches(List<Found> Pages, int Total, bool HasAllWords);

    private record Hit(long Id, int Total);

    private record Found(long Id, string Title, bool IsPrivate, string Space, string MarkedTitle, string? MarkedTags, string Snippet);
}
