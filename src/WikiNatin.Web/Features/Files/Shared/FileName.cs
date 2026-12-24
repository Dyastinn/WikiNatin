using System.Globalization;

namespace WikiNatin.Web.Features.Files;

public static class FileName
{
    private const int MaxLength = 200;

    // The name to show and to download as. It is never a path on the server.
    // Leaves out folders, and characters that some systems don't allow or that make a name look like something else.
    public static string Clean(string name)
    {
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        name = string.Concat(name.Where(letter => !"<>:\"|?*".Contains(letter)
            && char.GetUnicodeCategory(letter) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate)));
        name = name.Trim(' ', '.');
        var ending = Path.GetExtension(name);
        return name.Length <= MaxLength || ending.Length > 20
            ? name[..Math.Min(name.Length, MaxLength)]
            : name[..(MaxLength - ending.Length)] + ending;
    }

    // What comes after the last dot, in lower case. "report.pdf.exe" is an exe.
    public static string GetExtension(string name) => Path.GetExtension(name).TrimStart('.').ToLowerInvariant();
}
