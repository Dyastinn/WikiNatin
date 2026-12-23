using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace WikiNatin.Web.Features.Export;

// Where things are in the zip, by id. Site is our own address, because people also paste whole links.
public record ExportLinks(IReadOnlyDictionary<long, string> Pages, IReadOnlyDictionary<long, string> Files, string Site);

// Writes one file of the zip.
public static partial class PageWriter
{
    // Dark or light like the computer, and it needs no other file. The colors are the ones in tokens.css.
    private const string Style =
        "body{max-width:50rem;margin:2rem auto;padding:0 1rem;font:16px/1.6 system-ui,sans-serif}"
        + "img{max-width:100%}pre{overflow:auto;padding:1rem;border:1px solid #8886}"
        + "table{border-collapse:collapse}th,td{padding:.3rem .6rem;border:1px solid #8886}"
        + "aside,blockquote{margin:1rem 0;padding:.1rem 1rem;border-left:4px solid #8888}:root{color-scheme:light dark}"
        + "span[data-color]{color:var(--t)}mark{background:var(--m);color:light-dark(#1f2937,#e5e7eb)}"
        + "[data-color=red]{--t:light-dark(#b42318,#fca5a5);--m:light-dark(#fecaca,#6b2424)}"
        + "[data-color=orange]{--t:light-dark(#9a3b08,#fdba74);--m:light-dark(#fed7aa,#6b3a12)}"
        + "[data-color=yellow]{--t:light-dark(#854d0e,#fde047);--m:light-dark(#fef08a,#524509)}"
        + "[data-color=green]{--t:light-dark(#166534,#86efac);--m:light-dark(#bbf7d0,#17502c)}"
        + "[data-color=blue]{--t:light-dark(#1d4ed8,#93c5fd);--m:light-dark(#bfdbfe,#1f4377)}"
        + "[data-color=purple]{--t:light-dark(#7328c9,#d0b3ff);--m:light-dark(#e4d4ff,#4d3180)}"
        + "[data-color=pink]{--t:light-dark(#b01e63,#f9a8d4);--m:light-dark(#fbcfe8,#6b2149)}"
        + "[data-color=gray]{--t:light-dark(#565e6c,#b4bac5);--m:light-dark(#e2e4e8,#434956)}";

    // Tags is a line to show under the title. The images in the text that are in the zip are added to usedFiles.
    public static string WritePage(
        string title, string html, string? tags, string path, IReadOnlyList<long> attachments, string attachmentsTitle,
        IReadOnlyDictionary<long, string> names, ExportLinks links, ExportFormat format, ISet<long> usedFiles)
    {
        var body = new HtmlParser().ParseDocument(html).Body!;
        foreach (var image in body.QuerySelectorAll("img"))
        {
            var id = GetId(FileAddress(), image.GetAttribute("src"));
            if (id is not null && links.Files.TryGetValue(id.Value, out var file))
            {
                image.SetAttribute("src", ExportTree.GetLink(path, file));
                usedFiles.Add(id.Value);
            }
            else
            {
                image.Remove();
            }
        }

        foreach (var link in body.QuerySelectorAll("a[href]"))
        {
            var address = link.GetAttribute("href")!;
            if (address.StartsWith($"{links.Site}/", StringComparison.OrdinalIgnoreCase))
            {
                address = address[links.Site.Length..];
            }

            if (GetId(PageAddress(), address) is { } id && links.Pages.TryGetValue(id, out var page))
            {
                link.SetAttribute("href", ExportTree.GetLink(path, page));
            }
            else if (address.StartsWith('/') && !address.StartsWith("//", StringComparison.Ordinal))
            {
                // It isn't in the zip, so it leads to the wiki.
                link.SetAttribute("href", links.Site + address);
            }
        }

        var list = attachments.Select(id => (names[id], (string?)ExportTree.GetLink(path, links.Files[id]), 0)).ToList();
        if (format == ExportFormat.Markdown)
        {
            var line = tags is null ? "" : $"{MarkdownWriter.Escape(tags)}\n\n";
            var text = $"# {MarkdownWriter.Escape(title)}\n\n{line}{MarkdownWriter.Write(body)}\n";
            return list.Count == 0 ? text : $"{text}\n## {MarkdownWriter.Escape(attachmentsTitle)}\n\n{WriteList(list, format)}";
        }

        var content = tags is null ? body.InnerHtml : $"<p><small>{WebUtility.HtmlEncode(tags)}</small></p>\n{body.InnerHtml}";
        return WriteDocument(title, list.Count == 0
            ? content
            : $"{content}\n<h2>{WebUtility.HtmlEncode(attachmentsTitle)}</h2>\n{WriteList(list, format)}");
    }

    // The list of all pages. A section has no link.
    public static string WriteIndex(string title, IReadOnlyList<ExportEntry> entries, ExportFormat format)
    {
        var list = WriteList(
            entries.Select(entry => (
                entry.Item.Title,
                entry.Item.Kind == Data.NodeKind.Page ? ExportTree.GetLink("", entry.Path) : null,
                entry.Depth)),
            format);
        return format == ExportFormat.Markdown ? $"# {MarkdownWriter.Escape(title)}\n\n{list}" : WriteDocument(title, list);
    }

    private static string WriteList(IEnumerable<(string Text, string? Link, int Depth)> items, ExportFormat format)
    {
        var text = new StringBuilder();
        foreach (var (name, link, depth) in items)
        {
            if (format == ExportFormat.Markdown)
            {
                var words = MarkdownWriter.Escape(name);
                text.Append(' ', depth * 2).Append("- ").Append(link is null ? words : $"[{words}]({link})").Append('\n');
            }
            else
            {
                var words = WebUtility.HtmlEncode(name);
                text.Append(CultureInfo.InvariantCulture, $"<p style=\"margin:.3rem 0 .3rem {depth * 1.5}rem\">")
                    .Append(link is null ? words : $"<a href=\"{WebUtility.HtmlEncode(link)}\">{words}</a>")
                    .Append("</p>\n");
            }
        }

        return text.ToString();
    }

    private static string WriteDocument(string title, string body) =>
        $"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{WebUtility.HtmlEncode(title)}</title>
        <style>{Style}</style>
        </head>
        <body>
        <h1>{WebUtility.HtmlEncode(title)}</h1>
        {body}
        </body>
        </html>

        """;

    private static long? GetId(Regex form, string? address) =>
        form.Match(address ?? "") is { Success: true } match
        && long.TryParse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var id) ? id : null;

    [GeneratedRegex(@"\A/files/([0-9]+)\z")]
    private static partial Regex FileAddress();

    [GeneratedRegex(@"\A/pages/([0-9]+)(/[^/?#]*)?([?#].*)?\z")]
    private static partial Regex PageAddress();
}
