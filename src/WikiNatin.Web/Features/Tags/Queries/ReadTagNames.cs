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
            if (name == "" || names.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (names.Count == MaxOnPage || name.Length > MaxLength || name.Any(char.IsControl) || HasHalfEmoji(name))
            {
                return null;
            }

            names.Add(name.Normalize());
        }

        return names;
    }

    // Postgres refuses it.
    private static bool HasHalfEmoji(string name) => name.EnumerateRunes().Contains(Rune.ReplacementChar);
}
