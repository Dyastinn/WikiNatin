namespace WikiNatin.Web.Features.Shared;

// Finds rows of a short list, such as users, by a part of a word. Pages have too much text for this.
public static class SearchWords
{
    public const int MaxLength = 100;
    public const string Escape = "\\";
    private const int MaxWords = 5;

    // A pattern for ILIKE for each word. All of them have to match, in any order.
    // % and _ have a meaning in a pattern, so they are escaped. Postgres refuses the character \0.
    public static IReadOnlyList<string> ToPatterns(string? text) =>
        [.. (text ?? "")
            .Replace("\0", "")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Take(MaxWords)
            .Select(word => word.Length > MaxLength ? word[..MaxLength] : word)
            .Select(word => $"%{word.Replace(Escape, @"\\").Replace("%", @"\%").Replace("_", @"\_")}%")];
}
