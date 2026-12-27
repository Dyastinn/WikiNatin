using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace WikiNatin.Web.Features.Export;

// Writes the HTML of a page as Markdown, for GitHub and most other programs. Only knows what PageContentReader lets
// through. That also limits how deep it nests, so calling itself is safe.
public static partial class MarkdownWriter
{
    public static string Write(IElement body) => GetBlocks(body);

    // Text that means nothing special, such as a title.
    public static string Escape(string text) => Special().Replace(Spaces().Replace(text, " "), "\\$0");

    private static string GetBlocks(INode parent)
    {
        var result = "";
        var inline = "";
        foreach (var child in parent.ChildNodes)
        {
            if (child is IElement element && GetBlock(element) is { } block)
            {
                AddParagraph();
                Add(block, element.LocalName is "ul" or "ol" && parent is IElement { LocalName: "li" });
            }
            else
            {
                inline += GetInline(child);
            }
        }

        AddParagraph();
        return result;

        void AddParagraph()
        {
            Add(EscapeStart(inline.Trim()), false);
            inline = "";
        }

        // A list in a list follows without an empty line, so both stay compact.
        void Add(string block, bool isClose)
        {
            if (block.Length > 0)
            {
                result += (result.Length == 0 ? "" : isClose ? "\n" : "\n\n") + block;
            }
        }
    }

    // Null for what is part of a line.
    private static string? GetBlock(IElement element) => element.LocalName switch
    {
        "p" => EscapeStart(GetInlines(element).Trim()),
        "h2" or "h3" or "h4" => $"{new string('#', element.LocalName[1] - '0')} {GetInlines(element).Trim()}",
        "ul" or "ol" => GetList(element),
        "blockquote" => Indent(GetBlocks(element), "> ", "> "),
        "aside" => Indent($"[!{GetAlert(element)}]\n{GetBlocks(element)}", "> ", "> "),
        "pre" => GetCode(element),
        "hr" => "---",
        "table" => GetTable(element),
        _ => null,
    };

    private static string GetAlert(IElement element) => element.GetAttribute("data-kind") switch
    {
        "tip" => "TIP",
        "warning" => "WARNING",
        "danger" => "CAUTION",
        _ => "NOTE",
    };

    private static string GetList(IElement list)
    {
        var number = int.TryParse(list.GetAttribute("start"), CultureInfo.InvariantCulture, out var start) ? start : 1;
        return string.Join('\n', list.Children.Select(item =>
        {
            var mark = list.LocalName == "ol" ? $"{number++}. " : "- ";
            return Indent(GetBlocks(item), mark, new string(' ', mark.Length));
        }));
    }

    // The fence is longer than any row of ` in the code, so the code can't end it.
    private static string GetCode(IElement element)
    {
        var code = element.TextContent.TrimEnd('\n');
        var longest = Ticks().Matches(code).Select(match => match.Length).DefaultIfEmpty(0).Max();
        var fence = new string('`', Math.Max(3, longest + 1));
        return $"{fence}\n{code}\n{fence}";
    }

    // Markdown tables always have a heading, and each cell is one line.
    private static string GetTable(IElement table)
    {
        var rows = table.QuerySelectorAll("tr")
            .Select(row => row.Children.SelectMany(GetCells).ToList())
            .Where(row => row.Count > 0)
            .ToList();
        if (rows.Count == 0)
        {
            return "";
        }

        var width = rows.Max(row => row.Count);
        var lines = rows
            .Select(row => $"| {string.Join(" | ", row.Concat(Enumerable.Repeat("", width - row.Count)))} |")
            .ToList();
        lines.Insert(1, $"|{string.Concat(Enumerable.Repeat(" --- |", width))}");
        return string.Join('\n', lines);
    }

    // A cell over more columns is followed by empty ones.
    private static IEnumerable<string> GetCells(IElement cell)
    {
        yield return LineBreaks().Replace(GetBlocks(cell), "<br>");
        var span = int.TryParse(cell.GetAttribute("colspan"), CultureInfo.InvariantCulture, out var columns) ? columns : 1;
        for (var column = 1; column < Math.Min(span, 100); column++)
        {
            yield return "";
        }
    }

    private static string GetInlines(INode parent) => string.Concat(parent.ChildNodes.Select(GetInline));

    private static string GetInline(INode node) => node switch
    {
        IText text => Escape(text.Data),
        IElement element => element.LocalName switch
        {
            "strong" => Surround(GetInlines(element), "**"),
            "em" => Surround(GetInlines(element), "*"),
            "s" => Surround(GetInlines(element), "~~"),
            "code" => GetInlineCode(element.TextContent),
            "br" => "\\\n",
            "a" when element.GetAttribute("href") is { } address => $"[{GetInlines(element)}]({EscapeAddress(address)})",
            "img" => $"![{Escape(element.GetAttribute("alt") ?? "")}]({EscapeAddress(element.GetAttribute("src") ?? "")})",
            _ => GetInlines(element), // Such as underlined or colored text, which Markdown doesn't have.
        },
        _ => "",
    };

    // ** next to a space is shown as it is, so spaces go outside.
    private static string Surround(string text, string mark)
    {
        var words = text.Trim();
        if (words.Length == 0)
        {
            return text;
        }

        var start = text.IndexOf(words, StringComparison.Ordinal);
        return $"{text[..start]}{mark}{words}{mark}{text[(start + words.Length)..]}";
    }

    private static string GetInlineCode(string code)
    {
        var longest = Ticks().Matches(code).Select(match => match.Length).DefaultIfEmpty(0).Max();
        var mark = new string('`', longest + 1);
        var space = longest > 0 ? " " : "";
        return $"{mark}{space}{Spaces().Replace(code, " ")}{space}{mark}";
    }

    private static string EscapeAddress(string address) =>
        address.Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29").Replace("<", "%3C").Replace(">", "%3E").Replace("\\", "%5C");

    // A line that starts like a heading or a list, but isn't one.
    private static string EscapeStart(string text) => Start().Replace(text, "$1\\$2");

    private static string Indent(string text, string first, string others) =>
        first + string.Join('\n', text.Split('\n').Select((line, index) => index == 0 ? line : (others + line).TrimEnd()));

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[\\`*_\[\]<>~|]")]
    private static partial Regex Special();

    [GeneratedRegex(@"(?m)^(\d*)([#+\-=]|(?<=\d)[.)])")]
    private static partial Regex Start();

    [GeneratedRegex("`+")]
    private static partial Regex Ticks();

    [GeneratedRegex(@"\\?\n+")]
    private static partial Regex LineBreaks();
}
