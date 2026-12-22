using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace WikiNatin.Web.Features.Pages;

public record PageContent(string Html, string PlainText);

// Turns HTML from a browser into HTML that is safe to store and show.
// The editor's output can't be trusted, because anyone can send a form without the editor.
public class PageContentReader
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
        return new PageContent(body.InnerHtml, GetPlainText(body));
    }

    // Only what the editor can make.
    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        Replace(sanitizer.AllowedTags,
            "p", "h2", "h3", "h4", "ul", "ol", "li", "blockquote", "pre", "br", "hr",
            "aside", "table", "tbody", "tr", "th", "td",
            "a", "code", "em", "s", "strong", "u");
        Replace(sanitizer.AllowedAttributes, "href", "start", "colspan", "rowspan", "data-kind");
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
