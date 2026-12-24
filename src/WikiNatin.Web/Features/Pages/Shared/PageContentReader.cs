using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

// ImageIds are the uploaded files that the text shows as images.
public record PageContent(string Html, string PlainText, IReadOnlySet<long> ImageIds);

// Turns HTML from a browser into HTML that is safe to store and show.
// The editor's output can't be trusted, because anyone can send a form without the editor.
public partial class PageContentReader
{
    // Real pages nest a few levels. Thousands would crash the code that walks the tree.
    private const int MaxDepth = 100;

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "h2", "h3", "h4", "ul", "ol", "li", "blockquote", "pre", "br", "hr",
        "aside", "table", "tr", "th", "td",
    };

    private readonly HtmlSanitizer sanitizer = CreateSanitizer();

    // Null when the HTML is nested too deeply to be a real page.
    public PageContent? Read(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        if (IsTooDeep(document))
        {
            return null;
        }

        // Only what is inside the body. Without this, the body itself is removed as an unknown tag.
        var body = document.Body!;
        sanitizer.SanitizeDom(document, body);
        return CreateContent(body, id => id is not null);
    }

    // The same text with only these images.
    public static PageContent KeepImages(PageContent content, IReadOnlySet<long> ids) => content.ImageIds.IsSubsetOf(ids)
        ? content
        : CreateContent(new HtmlParser().ParseDocument(content.Html).Body!, id => id is not null && ids.Contains(id.Value));

    private static PageContent CreateContent(IElement body, Func<long?, bool> isKept)
    {
        var ids = new HashSet<long>();
        foreach (var image in body.QuerySelectorAll("img"))
        {
            var id = GetFileId(image.GetAttribute("src"));
            if (isKept(id))
            {
                ids.Add(id!.Value);
            }
            else
            {
                image.Remove();
            }
        }

        // Only an image has a size, in percent.
        foreach (var element in body.QuerySelectorAll("[width]"))
        {
            if (element.LocalName != "img" || !ImageWidth().IsMatch(element.GetAttribute("width")!))
            {
                element.RemoveAttribute("width");
            }
        }

        // Only colored and highlighted text has a color, and only one of ours. The words always stay.
        foreach (var element in body.QuerySelectorAll("span, mark, [data-color]"))
        {
            var isColored = element.LocalName is "span" or "mark";
            if (!isColored)
            {
                element.RemoveAttribute("data-color");
            }
            else if (!TextColors.Names.Contains(element.GetAttribute("data-color")))
            {
                element.Replace([.. element.ChildNodes]);
            }
        }

        return new PageContent(body.InnerHtml, GetPlainText(body), ids);
    }

    // Null when it isn't one of our files. Images of other sites would tell them who reads the page.
    private static long? GetFileId(string? address) =>
        FileAddress().Match(address ?? "") is { Success: true } match
        && long.TryParse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var id) ? id : null;

    [GeneratedRegex(@"\A/files/([1-9][0-9]*)\z")]
    private static partial Regex FileAddress();

    // 5% to 100%, like the editor.
    [GeneratedRegex(@"\A([5-9]|[1-9][0-9]|100)%\z")]
    private static partial Regex ImageWidth();

    // Only what the editor can make.
    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        Replace(sanitizer.AllowedTags,
            "p", "h2", "h3", "h4", "ul", "ol", "li", "blockquote", "pre", "br", "hr",
            "aside", "table", "tbody", "tr", "th", "td",
            "a", "code", "em", "img", "mark", "s", "span", "strong", "u");
        Replace(sanitizer.AllowedAttributes, "href", "src", "alt", "width", "start", "colspan", "rowspan", "data-color", "data-kind");
        Replace(sanitizer.AllowedSchemes, "http", "https", "mailto");
        sanitizer.AllowedCssProperties.Clear();
        sanitizer.AllowedAtRules.Clear();
        return sanitizer;
    }

    private static void Replace(ISet<string> allowed, params string[] values)
    {
        allowed.Clear();
        allowed.UnionWith(values);
    }

    // Goes through the tree without calling itself, so depth can't crash it.
    private static bool IsTooDeep(INode root)
    {
        var depth = 0;
        var node = root;

        while (true)
        {
            if (node.FirstChild is { } child)
            {
                node = child;
                if (++depth > MaxDepth)
                {
                    return true;
                }

                continue;
            }

            while (node.NextSibling is null)
            {
                if (node == root || node.Parent is not { } parent)
                {
                    return false;
                }

                node = parent;
                depth--;
            }

            node = node.NextSibling;
        }
    }

    // Every block starts on its own line, so words from two blocks never join together.
    private static string GetPlainText(IElement body)
    {
        var text = new StringBuilder();
        Append(body);
        var lines = text.ToString()
            .Split('\n')
            .Select(line => string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(line => line.Length > 0);
        return string.Join('\n', lines);

        void Append(INode node)
        {
            foreach (var child in node.ChildNodes)
            {
                if (child is IText words)
                {
                    text.Append(words.Data);
                    continue;
                }

                if (child is IElement { LocalName: "img" } image)
                {
                    text.Append('\n').Append(image.GetAttribute("alt")).Append('\n');
                    continue;
                }

                var isBlock = BlockTags.Contains(child.NodeName);
                if (isBlock)
                {
                    text.Append('\n');
                }

                Append(child);

                if (isBlock)
                {
                    text.Append('\n');
                }
            }
        }
    }
}
