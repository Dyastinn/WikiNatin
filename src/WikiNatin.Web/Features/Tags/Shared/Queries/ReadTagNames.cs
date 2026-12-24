using System.Text;

namespace WikiNatin.Web.Features.Tags;

public record ReadTagNamesQuery(IEnumerable<string?> Names);

public class ReadTagNamesHandler
{
    public const int MaxOnPage = 10;
    public const int MaxLength = 25;

    // The names as they are saved: without spaces around them, and each once. Null when there are too many, or one is too
    // long or has characters nobody can see. The page doesn't let people type those.
    public IReadOnlyList<string>? Handle(ReadTagNamesQuery query)
    {
        var names = new List<string>();
        foreach (var typed in query.Names)
        {
            var name = string.Join(' ', (typed ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (name.Any(char.IsControl) || HasBrokenCharacter(name))
            {
                return null;
            }

            // Before the other checks, because it can make a name longer, or the same as another one.
            name = name.Normalize();
            if (name == "" || names.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (names.Count == MaxOnPage || name.Length > MaxLength)
            {
                return null;
            }

            names.Add(name);
        }

        return names;
    }

    // Half an emoji, or U+FFFE. Normalize and Postgres refuse the first, and Normalize also the second.
    private static bool HasBrokenCharacter(string name) =>
        name.Contains('\uFFFE') || name.EnumerateRunes().Contains(Rune.ReplacementChar);
}
