using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Search;

// What to search for, as Postgres writes a tsquery. All also has the words that look like the typed ones, or mean the same.
// Pieces are the parts of All that a page can have, and LeftOut what it can't, or empty.
public record SearchedWords(string Exact, string All, IReadOnlyList<string> Pieces, string LeftOut);

public class SearchWordsReader(WikiDbContext db)
{
    // Finding similar words costs time for each word, so a long sentence is only searched as typed after these.
    private const int MaxSimilarFor = 10;
    private const int MaxSimilar = 8;

    // Null when there is no word in it.
    public async Task<SearchedWords?> ReadAsync(string text, CancellationToken cancellationToken)
    {
        var pieces = SearchPiece.Split(text);
        var texts = pieces.Select(piece => piece.Text).ToArray();
        var isWord = pieces.Select(piece => piece.Kind == SearchPieceKind.Word).ToArray();

        // exact: the piece as typed. "all" adds the words that begin with it, from 3 letters, and the words that look
        // like it. Those have at least 3 of 10 pieces of three letters in common, and differ in one letter, or two in
        // words of 7 letters or more. Not with numbers: 2025 is never a misspelled 2026.
        // The same for the beginning of a longer word, so prnt also finds printer. Only when no page has a word that
        // begins as typed, or reset would find restart, and the first two letters and the last are right.
        // The words an Admin says mean the same (spelling_variants) come with them.
        // A word such as nag-login is also searched as nag followed by login, because only those get marked in the results.
        var read = await db.Database.SqlQuery<Read>($"""
            SELECT exact::text AS exact,
                (exact
                    || CASE WHEN is_similar AND length(typed.letters) >= 3
                        THEN to_tsquery('simple', quote_literal(typed.piece) || ':*') ELSE '' END
                    || coalesce(other_words.words, '')
                    || coalesce(beginnings.words, ''))::text AS all
            FROM (
                SELECT piece, position, lower(replace(piece, '-', '')) AS letters,
                    is_word AND count(*) FILTER (WHERE is_word) OVER (ORDER BY position) <= {MaxSimilarFor} AS is_similar,
                    websearch_to_tsquery('simple', piece) AS exact
                FROM unnest({texts}, {isWord}) WITH ORDINALITY AS pieces (piece, is_word, position)
            ) AS typed
            LEFT JOIN LATERAL (
                SELECT string_agg(
                    quote_literal(word) || CASE WHEN word ~ '^[[:alpha:]]+(-[[:alpha:]]+)+$'
                        THEN ' | (' || replace(quote_literal(word), '-', $$' <-> '$$) || ')' ELSE '' END,
                    ' | ')::tsquery AS words
                FROM (
                    (
                        SELECT word
                        FROM search_words
                        WHERE typed.is_similar
                            AND typed.letters ~ '^[[:alpha:]]+$'
                            AND length(typed.letters) BETWEEN 4 AND 50
                            AND search_words.letters % typed.letters
                            AND levenshtein_less_equal(search_words.letters, typed.letters, 2)
                                <= CASE WHEN length(typed.letters) < 7 THEN 1 ELSE 2 END
                        ORDER BY similarity(search_words.letters, typed.letters) DESC, word
                        LIMIT {MaxSimilar}
                    )
                    UNION
                    SELECT unnest(words)
                    FROM spelling_variants
                    WHERE typed.is_similar AND lower(typed.piece) = ANY (words)
                ) AS others
            ) AS other_words ON true
            LEFT JOIN LATERAL (
                SELECT string_agg(quote_literal(beginning) || ':*', ' | ')::tsquery AS words
                FROM (
                    SELECT beginning
                    FROM search_words
                    CROSS JOIN LATERAL (
                        SELECT left(search_words.letters, length(typed.letters) + difference) AS beginning
                        FROM unnest(ARRAY[-1, 0, 1]) AS difference
                        WHERE difference <> 0 OR length(typed.letters) >= 7
                    ) AS cut
                    WHERE typed.is_similar
                        AND typed.letters ~ '^[[:alpha:]]+$'
                        AND length(typed.letters) BETWEEN 4 AND 50
                        AND search_words.letters LIKE left(typed.letters, 2) || '%'
                        AND search_words.letters = search_words.word
                        AND NOT EXISTS (SELECT FROM search_words AS known WHERE known.letters LIKE typed.letters || '%')
                        AND length(beginning) >= 4
                        AND right(beginning, 1) = right(typed.letters, 1)
                        AND levenshtein_less_equal(beginning, typed.letters, 2)
                            <= CASE WHEN length(typed.letters) < 7 THEN 1 ELSE 2 END
                    GROUP BY beginning
                    ORDER BY levenshtein(beginning, typed.letters), beginning
                    LIMIT {MaxSimilar}
                ) AS similar_beginnings
            ) AS beginnings ON true
            ORDER BY typed.position
            """).ToListAsync(cancellationToken);

        var exact = Join(pieces, [.. read.Select(piece => piece.Exact)]);
        if (exact == "")
        {
            return null;
        }

        var parts = pieces.Zip(read, (piece, words) => (IsLeftOut: piece.Text.StartsWith('-'), Words: words.All))
            .Where(part => part.Words != "")
            .ToLookup(part => part.IsLeftOut, part => $"({part.Words})");
        return new SearchedWords(
            exact, Join(pieces, [.. read.Select(piece => piece.All)]), [.. parts[false]], string.Join(" & ", parts[true]));
    }

    // All pieces between two "or" must be there. A piece without a word, such as "!", is empty.
    private static string Join(IReadOnlyList<SearchPiece> pieces, IReadOnlyList<string> queries)
    {
        var either = new List<List<string>> { new() };
        for (var index = 0; index < pieces.Count; index++)
        {
            if (pieces[index].Kind == SearchPieceKind.Or)
            {
                either.Add([]);
            }
            else if (queries[index] != "")
            {
                either[^1].Add($"({queries[index]})");
            }
        }

        return string.Join(" | ", either.Where(all => all.Count > 0).Select(all => $"({string.Join(" & ", all)})"));
    }

    private record Read(string Exact, string All);
}
