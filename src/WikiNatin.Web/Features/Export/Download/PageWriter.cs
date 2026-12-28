using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Export;

// Where things are in the zip, by id. Site is our own address, because people also paste whole links.
public record ExportLinks(IReadOnlyDictionary<long, string> Pages, IReadOnlyDictionary<long, string> Files, string Site);

// One page of the zip. Path is where it is in there. Tags is a line to show under the title.
public record ExportedPage(string Title, string Html, string Path, string? Tags, IReadOnlyList<ExportedFile> Attachments);

public record ExportedFile(long Id, string Name);

// Writes the text of the files in one zip. AttachmentsTitle is the heading above the attachments of a page.
public partial class PageWriter(ExportFormat format, ExportLinks links, string attachmentsTitle)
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

    // The images in the texts that were written so far, of those in the zip.
    public HashSet<long> UsedImages { get; } = [];

    public string WritePage(ExportedPage page)
    {
        var body = new HtmlParser().ParseDocument(page.Html).Body!;
        ChangeImages(body, page.Path);
        ChangeLinks(body, page.Path);
        var list = WriteList(
            page.Attachments.Select(file => (file.Name, (string?)ExportTree.GetLink(page.Path, links.Files[file.Id]), 0)));
        return format == ExportFormat.Markdown ? WriteMarkdown(page, body, list) : WriteHtml(page, body, list);
    }

    // Leads every image to its file in the zip. Takes out the ones that aren't in there.
    private void ChangeImages(IElement body, string path)
    {
        foreach (var image in body.QuerySelectorAll("img"))
        {
            var id = GetId(FileAddress(), image.GetAttribute("src"));
            if (id is not null && links.Files.TryGetValue(id.Value, out var file))
            {
                image.SetAttribute("src", ExportTree.GetLink(path, file));
                UsedImages.Add(id.Value);
            }
            else
            {
                image.Remove();
            }
        }
    }

    // Leads every link to a page of the wiki to its file in the zip, or else to the wiki.
    private void ChangeLinks(IElement body, string path)
    {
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
                link.SetAttribute("href", links.Site + address);
            }
        }
    }

    private string WriteMarkdown(ExportedPage page, IElement body, string attachments)
    {
        var tags = page.Tags is null ? "" : $"{MarkdownWriter.Escape(page.Tags)}\n\n";
        var text = $"# {MarkdownWriter.Escape(page.Title)}\n\n{tags}{MarkdownWriter.Write(body)}\n";
        return page.Attachments.Count == 0
            ? text
            : $"{text}\n## {MarkdownWriter.Escape(attachmentsTitle)}\n\n{attachments}";
    }

    private string WriteHtml(ExportedPage page, IElement body, string attachments)
    {
        var tags = page.Tags is null ? "" : $"<p><small>{WebUtility.HtmlEncode(page.Tags)}</small></p>\n";
        var text = $"{tags}{body.InnerHtml}";
        return WriteDocument(page.Title, page.Attachments.Count == 0
            ? text
            : $"{text}\n<h2>{WebUtility.HtmlEncode(attachmentsTitle)}</h2>\n{attachments}");
    }

    // The list of all pages. A section has no link.
    public string WriteIndex(string title, IReadOnlyList<ExportEntry> entries)
    {
        var list = WriteList(entries.Select(entry => (
            entry.Item.Title,
            entry.Item.Kind == NodeKind.Page ? ExportTree.GetLink("", entry.Path) : null,
            entry.Depth)));
        return format == ExportFormat.Markdown ? $"# {MarkdownWriter.Escape(title)}\n\n{list}" : WriteDocument(title, list);
    }

    private string WriteList(IEnumerable<(string Text, string? Link, int Depth)> items)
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
