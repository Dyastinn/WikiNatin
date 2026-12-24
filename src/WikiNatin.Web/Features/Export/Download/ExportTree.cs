using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Export;

public record ExportItem(long Id, long? ParentId, NodeKind Kind, string Title);

// Path is where a page is in the zip, such as wi-fi/reset.html, or the folder of a section. Depth is 0 at the top.
public record ExportEntry(ExportItem Item, string Path, int Depth);

// Gives every section a folder and every page a file, with names that work on every system.
public static class ExportTree
{
    // Windows has trouble with long paths.
    private const int MaxNameLength = 60;

    // Items are in the order people gave them. Starts with one item, or with everything at the top level. An item whose
    // section isn't in the list is left out, like when opening one section after the other.
    public static IReadOnlyList<ExportEntry> Create(IEnumerable<ExportItem> items, long? start, string ending)
    {
        var all = items.ToList();
        var children = all.ToLookup(item => item.ParentId);
        var entries = new List<ExportEntry>();
        var used = new HashSet<string> { $"index{ending}", "files" };
        var waiting = new Stack<(ExportItem Item, string Folder, int Depth)>();
        Add(start is null ? children[null] : all.Where(item => item.Id == start), "", 0);

        while (waiting.TryPop(out var next))
        {
            var name = Slug.From(next.Item.Title, next.Item.Kind == NodeKind.Page ? "page" : "section");
            name = name[..Math.Min(name.Length, MaxNameLength)].Trim('-');
            var end = next.Item.Kind == NodeKind.Page ? ending : "";
            var path = $"{next.Folder}{name}{end}";
            if (!used.Add(path))
            {
                path = $"{next.Folder}{name}-{next.Item.Id}{end}";
                used.Add(path);
            }

            entries.Add(new ExportEntry(next.Item, path, next.Depth));
            Add(children[next.Item.Id], $"{path}/", next.Depth + 1);
        }

        return entries;

        // Backwards, because the last one in comes out first.
        void Add(IEnumerable<ExportItem> found, string folder, int depth)
        {
            foreach (var item in found.Reverse())
            {
                waiting.Push((item, folder, depth));
            }
        }
    }

    // How to get from one page to another file: from a/b.html to files/c.png is ../files/c.png.
    public static string GetLink(string from, string to) =>
        string.Concat(Enumerable.Repeat("../", from.Count(letter => letter == '/')))
        + string.Join('/', to.Split('/').Select(Uri.EscapeDataString));
}
