using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig;

namespace WikiNatin.GuideSite;

// Turns Markdown into the HTML that the editor of WikiNatin makes.
public static class PageText
{
    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UsePipeTables().UseAlertBlocks().UseEmphasisExtras().Build();

    // Images go from "images/name.png" to the address the app gave them.
    public static string ToHtml(string markdown, IReadOnlyDictionary<string, string> images)
    {
        var body = new HtmlParser().ParseDocument(Markdown.ToHtml(markdown, Pipeline)).Body!;

        // "> [!TIP]" is a colored box.
        foreach (var box in body.QuerySelectorAll("div.markdown-alert"))
        {
            var kind = box.ClassList.Single(name => name.StartsWith("markdown-alert-", StringComparison.Ordinal))["markdown-alert-".Length..];
            box.QuerySelector(".markdown-alert-title")?.Remove();
            var aside = body.Owner!.CreateElement("aside");
            aside.SetAttribute("data-kind", kind switch { "tip" => "tip", "warning" => "warning", "caution" => "danger", _ => "info" });
            aside.Append([.. box.ChildNodes]);
            box.Replace(aside);
        }

        // The editor has the row with the headings between the others, and a paragraph in each cell.
        foreach (var table in body.QuerySelectorAll("table"))
        {
            var rows = table.QuerySelectorAll("tr").ToArray<INode>();
            var all = body.Owner!.CreateElement("tbody");
            all.Append(rows);
            table.Replace(Wrap(body.Owner!, "table", all));
        }

        foreach (var cell in body.QuerySelectorAll("th, td, li").Where(cell => cell.QuerySelector(":scope > p") is null))
        {
            var words = cell.ChildNodes.TakeWhile(child => child is not IElement { LocalName: "ul" or "ol" or "pre" }).ToArray();
            cell.Prepend(Wrap(body.Owner!, "p", words));
        }

        foreach (var image in body.QuerySelectorAll("img"))
        {
            image.SetAttribute("src", images[image.GetAttribute("src")!]);
        }

        return body.InnerHtml;
    }

    private static IElement Wrap(IDocument document, string tag, params INode[] inside)
    {
        var element = document.CreateElement(tag);
        element.Append(inside);
        return element;
    }
}
