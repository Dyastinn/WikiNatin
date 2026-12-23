using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

// Level is 1 for the biggest headings of the page, whatever size they have.
public record PageHeading(string Id, string Text, int Level);

// The headings of a page, and its HTML where each of them has the id that the links go to.
public partial record PageContents(string Html, IReadOnlyList<PageHeading> Headings)
{
    // Html is from a saved page, so it is already clean.
    public static PageContents From(string html)
    {
        var body = new HtmlParser().ParseDocument(html).Body!;
        var headings = body.QuerySelectorAll("h2, h3, h4")
            .Select(element => (Element: element, Text: Spaces().Replace(element.TextContent, " ").Trim()))
            .Where(heading => heading.Text.Length > 0)
            .ToList();
        if (headings.Count == 0)
        {
            return new PageContents(html, []);
        }

        var ids = new HashSet<string>();
        var top = headings.Min(heading => heading.Element.LocalName[1]);
        var list = new List<PageHeading>();
        foreach (var (element, text) in headings)
        {
            // The first part keeps it apart from the ids of the page around it, such as "actions".
            element.Id = Slug.MakeUnique($"h-{Slug.From(text, "heading")}", ids);
            ids.Add(element.Id);
            list.Add(new PageHeading(element.Id, text, element.LocalName[1] - top + 1));
        }

        return new PageContents(body.InnerHtml, list);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
