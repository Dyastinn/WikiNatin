using System.Text.RegularExpressions;

namespace WikiNatin.Web.Features.Search;

public enum SearchPieceKind
{
    // Also finds words that look like it, or begin with it.
    Word,

    // "In quotes" or -left out: only exactly these words.
    Exact,

    Or,
}

// A part of what someone typed in the search box.
public partial record SearchPiece(string Text, SearchPieceKind Kind)
{
    public static IReadOnlyList<SearchPiece> Split(string text) =>
        [.. Pieces().Matches(text).Select(match => new SearchPiece(match.Value, GetKind(match.Value)))];

    private static SearchPieceKind GetKind(string piece) =>
        piece.Equals("or", StringComparison.OrdinalIgnoreCase) ? SearchPieceKind.Or
        : piece.StartsWith('-') || piece.StartsWith('"') ? SearchPieceKind.Exact
        : SearchPieceKind.Word;

    // Quotes that are not closed go on until the end.
    [GeneratedRegex("""-*"[^"]*"?|[^\s"]+""")]
    private static partial Regex Pieces();
}
