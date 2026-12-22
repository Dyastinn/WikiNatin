using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

// Page is the page of the results, from 1. Without a space, it searches all of them.
public record SearchPagesQuery(long UserId, string? Text, int Page, long? SpaceId = null);

// Above are the names of the space and sections it is in, from the top down. TitleParts and Snippet have the found words
// marked. Snippet is the text around them.
public record SearchResult(
    long Id,
    string Title,
    bool IsPrivate,
    IReadOnlyList<string> Above,
    IReadOnlyList<TextPart> TitleParts,
    IReadOnlyList<TextPart> Snippet);

public partial class SearchPagesHandler(WikiDbContext db, SearchWordsReader readWords, ListAboveHandler listAbove)
{
    public const int PageSize = 20;
    public const int MaxLength = 200;
    private const int LastPage = 10_000;

    // Reading a whole long page again only for its snippet would make the search slow.
    private const int SnippetLength = 100_000;

    // The pages with all the words, in their newest title or text. "Words in quotes" must follow each other, -word
    // leaves pages out, and "or" finds either. A word in the title counts more than any number in the text, and a word as
    // it was typed more than one that looks like it.
    public async Task<CountedList<SearchResult>> HandleAsync(SearchPagesQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Clamp(query.Page, 1, LastPage);
        List<Found> found;
        try
        {
            var words = await readWords.ReadAsync(Clean(query.Text), cancellationToken);
            found = words is null ? [] : await FindAsync(query, words, page, cancellationToken);
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.ProgramLimitExceeded)
        {
            found = []; // Such as 200 dashes: each one says to leave out what is after it.
        }

        if (found.Count == 0)
        {
            // Too far, for example in an old link. The first page again.
            return page > 1
                ? await HandleAsync(query with { Page = 1 }, cancellationToken)
                : new CountedList<SearchResult>([], 1, PageSize, 0);
        }

        var sections = await listAbove.HandleAsync(new ListAboveQuery([.. found.Select(item => item.Id)]), cancellationToken);
        return new CountedList<SearchResult>(
            [.. found.Select(item => new SearchResult(
                item.Id,
                item.Title,
                item.IsPrivate,
                [item.Space, .. sections[item.Id]],
                Headline.Read(item.MarkedTitle),
                Headline.Read(item.Snippet)))],
            page,
            PageSize,
            found[0].Total);
    }

    // Leaves out what the user can't view before counting, so not even the number says that it exists.
    // Marking the words is slow, so that is only done for the results on this page.
    private Task<List<Found>> FindAsync(
        SearchPagesQuery query, SearchedWords searched, int page, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<Found>($"""
            WITH visible AS MATERIALIZED (
                SELECT node_id FROM access_in_spaces({query.UserId}, {query.SpaceId})
            ),
            found AS MATERIALIZED (
                SELECT nodes.id, nodes.title, nodes.is_private, spaces.name AS space, (count(*) OVER ())::int AS total,
                    4 * ts_rank(page_search.search_vector, exact) + ts_rank(page_search.search_vector, words) AS rank, words
                FROM (SELECT {searched.Exact}::tsquery AS exact, {searched.All}::tsquery AS words) AS searched
                JOIN page_search ON page_search.search_vector @@ words
                JOIN visible ON visible.node_id = page_search.node_id
                JOIN nodes ON nodes.id = page_search.node_id
                JOIN spaces ON spaces.id = nodes.space_id
                ORDER BY rank DESC, nodes.title, nodes.id
                LIMIT {PageSize} OFFSET {(page - 1) * PageSize}
            )
            SELECT found.id, found.title, found.is_private, found.space, found.total,
                ts_headline('simple', translate(found.title, {Headline.Real}, {Headline.Hidden}), words,
                    {Headline.TitleOptions}) AS marked_title,
                ts_headline('simple', translate(newest.text, {Headline.Real}, {Headline.Hidden}), words,
                    {Headline.TextOptions}) AS snippet
            FROM found
            CROSS JOIN LATERAL (
                SELECT left(plain_text, {SnippetLength}) AS text
                FROM page_revisions
                WHERE node_id = found.id
                ORDER BY number DESC
                LIMIT 1
            ) AS newest
            ORDER BY found.rank DESC, found.title, found.id
            """).ToListAsync(cancellationToken);

    // Postgres refuses a null character and half of an emoji, which cutting could leave. Slashes and < >
    // become spaces, as in the pages (page_search_words in the migrations).
    private static string Clean(string? text)
    {
        var clean = Separators().Replace(text ?? "", " ").Trim();
        if (clean.Length <= MaxLength)
        {
            return clean;
        }

        return clean[..(char.IsHighSurrogate(clean[MaxLength - 1]) ? MaxLength - 1 : MaxLength)];
    }

    [GeneratedRegex(@"[\0/\\<>]")]
    private static partial Regex Separators();

    private record Found(long Id, string Title, bool IsPrivate, string Space, int Total, string MarkedTitle, string Snippet);
}
