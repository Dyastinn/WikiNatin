using System.Net;
using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace WikiNatin.GuideSite;

// Saves what WikiNatin shows a reader as files. It follows every link, starting at the home page, and stops with an error
// when one leads to something that the site doesn't have.
public partial class SiteWriter(Places places, string folder, string root)
{
    // What needs a server. The rest of the page stays as the app made it.
    private const string NeedsServer =
        "form, .account-menu, details.reply, .page-actions, [popovertarget=actions], script[src*=htmx], meta[name=htmx-config], script[src*='menu.js']";

    private readonly Queue<string> waiting = new(["/", "/spaces"]);
    private readonly Dictionary<string, string> addresses = new(places.Addresses) { ["/"] = "", ["/spaces"] = "spaces/" };
    private readonly HashSet<string> assets = [];

    // From the address on the site to the ids on that page, and every link with a "#".
    private readonly Dictionary<string, HashSet<string>> ids = [];
    private readonly List<(string From, string To, string Id)> anchors = [];

    public async Task<int> WriteAsync(string ownAssets)
    {
        Directory.CreateDirectory(folder);
        File.Copy(Path.Combine(ownAssets, "guide.css"), Path.Combine(folder, "guide.css"), overwrite: true);
        File.WriteAllText(Path.Combine(folder, ".nojekyll"), ""); // GitHub Pages shows the files as they are.

        var seen = new HashSet<string>(waiting);
        while (waiting.TryDequeue(out var path))
        {
            var document = await OpenAsync(path);
            var place = addresses[path];
            foreach (var next in Change(document, place).Where(seen.Add))
            {
                waiting.Enqueue(next);
            }

            await SaveAsync($"{place}index.html", document);
        }

        // GitHub Pages shows this one for an address that isn't there.
        var notFound = await OpenAsync("/not-here", HttpStatusCode.NotFound);
        Change(notFound, "404");
        await SaveAsync("404.html", notFound);

        await SaveAssetsAsync();
        CheckAnchors();
        return seen.Count;
    }

    private async Task<IHtmlDocument> OpenAsync(string path, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await places.Reader.GetAsync(path);
        if (response.StatusCode != expected || response.RequestMessage!.RequestUri!.AbsolutePath == "/signin")
        {
            throw new InvalidOperationException($"{path} answered {(int)response.StatusCode}.");
        }

        return new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync());
    }

    // Returns the pages it links to.
    private List<string> Change(IHtmlDocument document, string place)
    {
        foreach (var element in document.QuerySelectorAll(NeedsServer))
        {
            element.Remove();
        }

        if (document.QuerySelector(".page-comments") is { } comments && comments.QuerySelector("li") is null)
        {
            comments.Remove();
        }

        // Only the section with the open page stays open. The others open with a click.
        foreach (var section in document.QuerySelectorAll(".tree details").Where(section =>
            section.QuerySelector("[aria-current]") is null && section.ParentElement!.QuerySelector(":scope > [aria-current]") is null))
        {
            section.RemoveAttribute("open");
        }

        ids[place] = [.. document.QuerySelectorAll("[id]").Select(element => element.Id!)];
        var next = new List<string>();
        foreach (var element in document.QuerySelectorAll("a[href], link[href]"))
        {
            element.SetAttribute("href", ChangeAddress(element.GetAttribute("href")!, place, next));
        }

        foreach (var element in document.QuerySelectorAll("img[src], script[src]"))
        {
            element.SetAttribute("src", ChangeAddress(element.GetAttribute("src")!, place, next));
        }

        AddNote(document);
        return next;
    }

    private string ChangeAddress(string link, string place, List<string> next)
    {
        if (link.StartsWith('#'))
        {
            anchors.Add((place, place, link[1..]));
            return link;
        }

        if (!link.StartsWith('/'))
        {
            return link; // Another site.
        }

        var parts = link.Split('#');
        var path = parts[0].Split('?')[0];
        var hash = parts.Length > 1 ? $"#{parts[1]}" : "";
        string target;
        if (path.StartsWith("/guide/", StringComparison.Ordinal))
        {
            // In our own texts: "/guide/it-support/..." is the address on the site, because the app gives the numbers.
            target = $"{path["/guide/".Length..]}/";
            if (!addresses.ContainsValue(target))
            {
                throw new InvalidOperationException($"A page has a link to {link}, which isn't on the site.");
            }
        }
        else if (Path.HasExtension(path) && !path.StartsWith("/files/", StringComparison.Ordinal))
        {
            assets.Add(path);
            return root + link;
        }
        else
        {
            target = FindPage(path, link, next);
        }

        if (hash != "")
        {
            anchors.Add((place, target, parts[1]));
        }

        return $"{root}/{target}{hash}";
    }

    // "/pages/5/the-title" is in the list as "/pages/5".
    private string FindPage(string path, string link, List<string> next)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var key = "/" + string.Join('/', parts.Take(2));
        if (parts is ["tags", _, var name])
        {
            addresses.TryAdd(key, $"tags/{name}/");
        }

        if (!addresses.TryGetValue(key, out var target))
        {
            throw new InvalidOperationException($"The site has a link to {link}, which it doesn't have.");
        }

        if (!key.StartsWith("/files/", StringComparison.Ordinal))
        {
            next.Add(key);
        }
        else
        {
            assets.Add(key);
        }

        return target;
    }

    // Says on every page that this is a copy.
    private void AddNote(IHtmlDocument document)
    {
        var style = document.CreateElement("link");
        style.SetAttribute("rel", "stylesheet");
        style.SetAttribute("href", $"{root}/guide.css");
        document.Head!.Append(style);

        var note = document.CreateElement("p");
        note.ClassName = "copy-note";
        note.InnerHtml =
            $"""
            <strong>This is a saved copy of a real WikiNatin.</strong> You can read everything. Signing in, writing and searching only work in
            <a href="{root}/install-wikinatin/">your own WikiNatin</a>.
            <a href="https://github.com/Dyastinn/WikiNatin">Code on GitHub</a>
            """;
        document.QuerySelector("main")!.Prepend(note);
    }

    private async Task SaveAsync(string path, IHtmlDocument document)
    {
        var file = Path.Combine(folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, document.ToHtml());
    }

    private async Task SaveAssetsAsync()
    {
        var waiting = new Queue<string>(assets);
        while (waiting.TryDequeue(out var path))
        {
            var name = addresses.GetValueOrDefault(path, path[1..]);
            var file = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllBytesAsync(file, await places.Reader.GetByteArrayAsync(path));

            // A style names its fonts and icons itself: url("../icons/check.svg").
            var style = path.EndsWith(".css", StringComparison.Ordinal) ? await File.ReadAllTextAsync(file) : "";
            foreach (Match used in UsedInStyle().Matches(style))
            {
                if (assets.Add($"/{used.Groups[1].Value}"))
                {
                    waiting.Enqueue($"/{used.Groups[1].Value}");
                }
            }
        }
    }

    private void CheckAnchors()
    {
        var wrong = anchors.Where(anchor => !ids.TryGetValue(anchor.To, out var there) || !there.Contains(anchor.Id)).ToList();
        if (wrong.Count > 0)
        {
            throw new InvalidOperationException(
                "Links to a heading that isn't there: " + string.Join(", ", wrong.Select(link => $"{link.From} -> {link.To}#{link.Id}")));
        }
    }

    [GeneratedRegex(@"url\(""\.\./([^""]+)""\)")]
    private static partial Regex UsedInStyle();
}
