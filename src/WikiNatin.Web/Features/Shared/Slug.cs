using System.Globalization;
using System.Text;

namespace WikiNatin.Web.Features.Shared;

// Turns a name into the readable part of an address: "Año 2026!" becomes "ano-2026".
// A name without any letter or number becomes the fallback.
public static class Slug
{
    // Leaves room for a "-2" ending within the 200 characters of the column.
    private const int MaxLength = 190;

    public static string From(string name, string fallback)
    {
        var slug = new StringBuilder();

        // FormD splits "ñ" into "n" and its mark, so the mark can be dropped.
        foreach (var character in name.Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                slug.Append(char.ToLowerInvariant(character));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark
                && slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var result = slug.ToString();
        result = result[..Math.Min(result.Length, MaxLength)].Trim('-');
        return result.Length > 0 ? result : fallback;
    }

    // The slug itself if it is free, otherwise the first free one of "slug-2", "slug-3"...
    public static string MakeUnique(string slug, IReadOnlySet<string> taken)
    {
        var candidate = slug;
        for (var number = 2; taken.Contains(candidate); number++)
        {
            candidate = $"{slug}-{number}";
        }

        return candidate;
    }
}
