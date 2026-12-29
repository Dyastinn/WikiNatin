using System.Text.RegularExpressions;

namespace WikiNatin.GuideSite;

// The install guides in docs/ as a space: a section for each file, and a page for each heading ("## "). The files stay the
// only source, because the tests run the commands in them.
public static partial class InstallGuide
{
    // The name is empty for a file that is one page, in the last section.
    private static readonly (string File, string Section)[] Guides =
    [
        ("install.md", "With Docker"),
        ("install-without-docker.md", "On Ubuntu, without Docker"),
        ("install-on-windows.md", "On Windows, without Docker"),
    ];

    private static readonly (string File, string Title)[] SignIn =
    [
        ("company-login.md", "Sign in with Microsoft or Google"),
        ("windows-login.md", "Sign in with a Windows account"),
    ];

    private const string SignInSection = "Accounts from work";

    public static GuideSpace Read(string docs)
    {
        // "install.md#4-https" to the address of that page here.
        var addresses = new Dictionary<string, string>();
        var sections = Guides.Select(guide => ReadGuide(docs, guide.File, guide.Section, addresses)).ToList();
        sections.Add(new GuideSection(SignInSection, [.. SignIn.Select(guide => ReadOnePage(docs, guide.File, guide.Title, addresses, SignInSection))]));

        // Without a section, so it is easy to find next to them.
        sections.Add(new GuideSection(null, [ReadOnePage(docs, "settings.md", "All settings", addresses, inSection: null)]));

        // Only now all addresses are known.
        return new GuideSpace(
            "Install WikiNatin",
            "Everything to get your own WikiNatin running, step by step.",
            [.. sections.Select(section => section with
            {
                Pages = [.. section.Pages.Select(page => page with { Markdown = ChangeLinks(page, addresses) })],
            })]);
    }

    private static GuideSection ReadGuide(string docs, string file, string name, Dictionary<string, string> addresses)
    {
        var parts = Heading().Split(ReadText(docs, file)); // The text before the first heading, then a title and a text each time.
        var place = $"/guide/install-wikinatin/{Slugs.From(name)}";
        var pages = new List<GuidePage> { new("Start here", ListOfSteps().Replace(WithoutTitle(parts[0]), "")) { Folder = file } };
        addresses[file] = $"{place}/start-here";

        for (var i = 1; i < parts.Length; i += 2)
        {
            pages.Add(new GuidePage(parts[i], parts[i + 1].Trim()) { Folder = file });
            var address = $"{place}/{Slugs.From(parts[i])}";
            addresses[$"{file}#{Slugs.FromOnGitHub(parts[i])}"] = address;
            AddHeadings(file, parts[i + 1], address, addresses);
        }

        return new GuideSection(name, pages);
    }

    private static GuidePage ReadOnePage(string docs, string file, string title, Dictionary<string, string> addresses, string? inSection)
    {
        var text = WithoutTitle(ReadText(docs, file));
        var address = $"/guide/install-wikinatin/{(inSection is null ? "" : $"{Slugs.From(inSection)}/")}{Slugs.From(title)}";
        addresses[file] = address;
        AddHeadings(file, text, address, addresses);
        return new GuidePage(title, text) { Folder = file };
    }

    private static void AddHeadings(string file, string text, string address, Dictionary<string, string> addresses)
    {
        foreach (Match heading in AnyHeading().Matches(text))
        {
            var title = heading.Groups[1].Value;
            addresses.TryAdd($"{file}#{Slugs.FromOnGitHub(title)}", $"{address}#h-{Slugs.From(title)}");
        }
    }

    // Folder is the file it comes from here, for a link such as "#4-https".
    private static string ChangeLinks(GuidePage page, Dictionary<string, string> addresses) =>
        DocLink().Replace(page.Markdown.Replace("](../", "](https://github.com/Dyastinn/WikiNatin/blob/main/", StringComparison.Ordinal), link =>
        {
            var target = link.Groups[1].Value + link.Groups[2].Value;
            target = target.StartsWith('#') ? page.Folder + target : target;
            return addresses.TryGetValue(target, out var address)
                ? $"]({address})"
                : throw new InvalidOperationException($"{page.Folder} has a link to {target}, which isn't on the site.");
        });

    private static string ReadText(string docs, string file) =>
        File.ReadAllText(Path.Combine(docs, file)).ReplaceLineEndings("\n");

    private static string WithoutTitle(string text) => text[(text.IndexOf('\n') + 1)..].Trim();

    [GeneratedRegex(@"^## (.+)\n", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex("^#{2,4} (.+)$", RegexOptions.Multiline)]
    private static partial Regex AnyHeading();

    // "1. [What you need](#1-what-you-need)". The sidebar shows them.
    [GeneratedRegex(@"^\d+\. \[[^\]]+\]\(#[^)]+\)\n?", RegexOptions.Multiline)]
    private static partial Regex ListOfSteps();

    [GeneratedRegex(@"\]\(([a-z-]+\.md)?(#[^)]+)?\)")]
    private static partial Regex DocLink();
}
