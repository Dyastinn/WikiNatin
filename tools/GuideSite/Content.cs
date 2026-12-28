using System.Text.RegularExpressions;

namespace WikiNatin.GuideSite;

public record GuideSpace(string Name, string Description, List<GuideSection> Sections)
{
    // Everything in it, with the address it gets on the site.
    public string Slug => Slugs.From(Name);
}

// Without a name, its pages are at the top of the space.
public record GuideSection(string? Name, List<GuidePage> Pages);

// Images and Files are paths on disk. An image is in the text as "images/name.png".
public record GuidePage(string Title, string Markdown)
{
    public string Author { get; init; } = People.Editor;
    public string[] Tags { get; init; } = [];
    public string[] Files { get; init; } = [];
    public string? Folder { get; init; }
    public bool IsPinned { get; init; }

    // Each line is "Name: text". A line that starts with ">" answers the one above it.
    public string[] Comments { get; init; } = [];
}

// The pages in Content/. A folder is a space, a folder in it a section, and a file a page. The number in front of a name is
// only for the order. A space has its description in "description.txt".
public static partial class Content
{
    public static List<GuideSpace> Read(string folder) =>
        [.. Directory.GetDirectories(folder).Where(path => Number().IsMatch(Path.GetFileName(path))).Order(StringComparer.Ordinal).Select(ReadSpace)];

    private static GuideSpace ReadSpace(string folder)
    {
        var sections = Directory.GetDirectories(folder)
            .Where(path => Number().IsMatch(Path.GetFileName(path)))
            .Order(StringComparer.Ordinal)
            .Select(path => new GuideSection(GetName(path), ReadPages(path)));
        return new GuideSpace(
            GetName(folder),
            File.ReadAllText(Path.Combine(folder, "description.txt")).Trim(),
            [new GuideSection(null, ReadPages(folder)), .. sections]);
    }

    private static List<GuidePage> ReadPages(string folder) =>
        [.. Directory.GetFiles(folder, "*.md").Order(StringComparer.Ordinal).Select(ReadPage)];

    // First the title, then lines such as "Tags: printer, network", an empty line, and the text.
    private static GuidePage ReadPage(string path)
    {
        var parts = File.ReadAllText(path).ReplaceLineEndings("\n").Split("\n\n", 2);
        var lines = parts[0].Split('\n');
        var details = lines.Skip(1).Select(line => line.Split(": ", 2)).ToLookup(line => line[0], line => line[1]);
        string[] ReadList(string name) => details[name].SingleOrDefault()?.Split(", ") ?? [];
        var folder = Path.GetDirectoryName(path)!;

        return new GuidePage(lines[0].TrimStart('#', ' '), parts[1])
        {
            Author = details["Author"].SingleOrDefault() ?? People.Editor,
            Tags = ReadList("Tags"),
            Files = [.. ReadList("Files").Select(name => Path.Combine(folder, name))],
            Folder = folder,
            IsPinned = details["Pinned"].Any(),
            Comments = [.. details["Comment"]],
        };
    }

    private static string GetName(string path) => Number().Replace(Path.GetFileName(path), "");

    [GeneratedRegex(@"\A\d+ ")]
    private static partial Regex Number();
}
