using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

// Postgres picks the part of a text around the found words (ts_headline). It would leave out <tags> and what is in a
// <script>, and read "user/password" as one word. So it gets other characters instead, which no text uses, and Read
// puts the real ones back. Two more say where a found word begins and ends.
public static class Headline
{
    private const char Start = '\uE004';
    private const char End = '\uE005';

    // For translate(text, Real, Hidden). Start and End have nothing to become, so they are removed from the text.
    public const string Real = "/\\<>\uE004\uE005";
    public const string Hidden = "\uE000\uE001\uE002\uE003";

    public const string TitleOptions = "HighlightAll=true, StartSel=\uE004, StopSel=\uE005";

    // Up to two places in the text. Without a match, as when only the title has the words, its beginning.
    public const string TextOptions =
        "MaxFragments=2, MinWords=12, MaxWords=24, ShortWord=0, FragmentDelimiter=\" … \", StartSel=\uE004, StopSel=\uE005";

    // Start and End take turns, so every second part is a match.
    public static IReadOnlyList<TextPart> Read(string headline) =>
        [.. headline
            .Split(Start, End)
            .Select((text, index) => new TextPart(PutBack(text), index % 2 == 1))
            .Where(part => part.Text.Length > 0)];

    private static string PutBack(string text)
    {
        for (var index = 0; index < Hidden.Length; index++)
        {
            text = text.Replace(Hidden[index], Real[index]);
        }

        return text;
    }
}
