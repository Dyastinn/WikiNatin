using AngleSharp.Html.Parser;
using WikiNatin.Data;
using WikiNatin.Web.Features.Export;

namespace WikiNatin.Tests;

public class ExportTests
{
    [Theory]
    [InlineData("<p>One</p><p>Two <strong>bold</strong> <em>and</em> <s>gone</s> <u>line</u></p>", "One\n\nTwo **bold** *and* ~~gone~~ line")]
    [InlineData("<p><mark data-color=\"yellow\">a <span data-color=\"red\">b</span></mark></p>", "a b")]
    [InlineData("<h2>Steps</h2><h4>Small</h4><hr>", "## Steps\n\n#### Small\n\n---")]
    [InlineData("<ul><li><p>a</p><ul><li><p>b</p></li></ul></li><li><p>c</p></li></ul>", "- a\n  - b\n- c")]
    [InlineData("<ol start=\"9\"><li><p>a</p></li><li><p>b</p><p>more</p></li></ol>", "9. a\n10. b\n\n    more")]
    [InlineData("<blockquote><p>a</p><p>b</p></blockquote>", "> a\n>\n> b")]
    [InlineData("<aside data-kind=\"danger\"><p>Hot</p></aside>", "> [!CAUTION]\n> Hot")]
    [InlineData("<pre><code>ls -la\n*x*\n</code></pre>", "```\nls -la\n*x*\n```")]
    [InlineData("<pre><code>a ``` b</code></pre>", "````\na ``` b\n````")]
    [InlineData("<p><code>a`b</code></p>", "`` a`b ``")]
    [InlineData("<p>a<br>b</p>", "a\\\nb")]
    [InlineData("<p><a href=\"https://example.com/a (1)\">x</a></p>", "[x](https://example.com/a%20%281%29)")]
    [InlineData("<table><tbody><tr><th><p>A</p></th><th><p>B|C</p></th></tr><tr><td colspan=\"2\"><p>1</p><p>2</p></td></tr></tbody></table>",
        "| A | B\\|C |\n| --- | --- |\n| 1<br>2 |  |")]
    [InlineData("<p>a<strong> b </strong>c</p>", "a **b** c")]
    public void Html_becomes_markdown(string html, string expected) => Assert.Equal(expected, Write(html));

    [Theory]
    [InlineData("&lt;script&gt; *a* _b_ [c]", "\\<script\\> \\*a\\* \\_b\\_ \\[c\\]")]
    [InlineData("# not a heading", "\\# not a heading")]
    [InlineData("- not a list", "\\- not a list")]
    [InlineData("2026. not a list", "2026\\. not a list")]
    [InlineData("Version 1.5 is out", "Version 1.5 is out")]
    public void Text_never_becomes_markup(string text, string expected) => Assert.Equal(expected, Write($"<p>{text}</p>"));

    [Fact]
    public void Every_item_gets_its_own_path()
    {
        var entries = ExportTree.Create(
        [
            new(1, null, NodeKind.Section, "Wi-Fi"),
            new(2, 1, NodeKind.Page, "Reset"),
            new(3, 1, NodeKind.Page, "Reset!"),
            new(4, null, NodeKind.Page, "Index"),
            new(5, null, NodeKind.Section, "Files"),
            new(6, 99, NodeKind.Page, "In something hidden"),
            new(7, null, NodeKind.Page, "文書"),
        ], null, ".md");

        Assert.Equal(
            ["wi-fi", "wi-fi/reset.md", "wi-fi/reset-3.md", "index-4.md", "files-5", "page.md"], entries.Select(entry => entry.Path));
        Assert.Equal([0, 1, 1, 0, 0, 0], entries.Select(entry => entry.Depth));
    }

    [Fact]
    public void One_section_starts_at_the_top()
    {
        ExportItem[] items = [new(1, null, NodeKind.Section, "A"), new(2, 1, NodeKind.Section, "B"), new(3, 2, NodeKind.Page, "C"), new(4, 1, NodeKind.Page, "D")];

        Assert.Equal(["b", "b/c.html"], ExportTree.Create(items, 2, ".html").Select(entry => entry.Path));
    }

    [Theory]
    [InlineData("a.html", "b/c.html", "b/c.html")]
    [InlineData("a/b/c.html", "files/1-my file.png", "../../files/1-my%20file.png")]
    public void Links_go_from_one_file_to_the_other(string from, string to, string expected) =>
        Assert.Equal(expected, ExportTree.GetLink(from, to));

    // Such as one from a page that this person can't open. Its address would lead nowhere, or show that it exists.
    [Theory]
    [InlineData(ExportFormat.Html)]
    [InlineData(ExportFormat.Markdown)]
    public void Only_images_in_the_zip_stay_in_the_text(ExportFormat format)
    {
        var used = new HashSet<long>();
        var links = new ExportLinks(
            new Dictionary<long, string>(), new Dictionary<long, string> { [1] = "files/1-map.png" }, "https://wiki.example.com");

        var text = PageWriter.WritePage(
            "Reset", "<p>a</p><img src=\"/files/1\" alt=\"Map\"><img src=\"/files/2\" alt=\"Secret\"><img alt=\"None\">", null, "reset", [],
            "Attachments", new Dictionary<long, string>(), links, format, used);

        Assert.Contains("files/1-map.png", text);
        Assert.DoesNotContain("files/2", text);
        Assert.DoesNotContain("Secret", text);
        Assert.DoesNotContain("None", text);
        Assert.Equal([1], used);
    }

    private static string Write(string html) => MarkdownWriter.Write(new HtmlParser().ParseDocument(html).Body!);
}
