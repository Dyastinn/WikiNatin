using WikiNatin.Web.Features.Pages;

namespace WikiNatin.Tests;

public class PageContentReaderTests
{
    private readonly PageContentReader reader = new();

    [Theory]
    [InlineData("<p>Hi</p><script>alert(1)</script>", "<p>Hi</p>")]
    [InlineData("<p onclick=\"alert(1)\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<img src=\"x\" onerror=\"alert(1)\">", "")]
    [InlineData("<img src=\"https://example.com/files/1\">", "")]
    [InlineData("<img src=\"//example.com/files/1\">", "")]
    [InlineData("<img src=\"data:image/png;base64,AAAA\">", "")]
    [InlineData("<img src=\"/files/1?x\"><img src=\"/files/../signout\"><img src=\"/files/99999999999999999999\"><img>", "")]
    [InlineData("<img src=\"/files/1\" onload=\"alert(1)\" style=\"width:9999px\" srcset=\"https://example.com/a 2x\">", "<img src=\"/files/1\">")]
    [InlineData("<img src=\"/files/1\" width=\"101%\"><img src=\"/files/1\" width=\"4%\"><img src=\"/files/1\" width=\"99999\">", "<img src=\"/files/1\"><img src=\"/files/1\"><img src=\"/files/1\">")]
    [InlineData("<table width=\"50%\"><tbody><tr><td width=\"50%\">1</td></tr></tbody></table>", "<table><tbody><tr><td>1</td></tr></tbody></table>")]
    [InlineData("<a href=\"javascript:alert(1)\">link</a>", "<a>link</a>")]
    [InlineData("<a href=\"&#106;avascript:alert(1)\">link</a>", "<a>link</a>")]
    [InlineData("<a href=\"data:text/html,x\">link</a>", "<a>link</a>")]
    [InlineData("<p style=\"position:fixed\" class=\"button\" id=\"x\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<svg><script>alert(1)</script></svg>", "")]
    [InlineData("<iframe src=\"https://example.com\"></iframe>", "")]
    [InlineData("<form action=\"/x\"><input name=\"a\"></form>", "")]
    [InlineData("<style>body{display:none}</style><p>Hi</p>", "<p>Hi</p>")]
    [InlineData("<aside data-kind=\"tip\" class=\"x\" data-command=\"y\"><p>Hi</p></aside>", "<aside data-kind=\"tip\"><p>Hi</p></aside>")]
    [InlineData("<p><span style=\"color:red\">a</span> <span data-color=\"red;x\">b</span> <mark>c</mark></p>", "<p>a b c</p>")]
    [InlineData("<p data-color=\"red\"><span data-color=\"none\"><mark data-color=\"blue\" style=\"x\" class=\"y\">a</mark></span></p>", "<p><mark data-color=\"blue\">a</mark></p>")]
    [InlineData("<table style=\"width:9999px\" onclick=\"a()\"><colgroup><col></colgroup><tbody><tr><td background=\"x\">1</td></tr></tbody></table>", "<table><tbody><tr><td>1</td></tr></tbody></table>")]
    public void Dangerous_html_is_removed(string html, string expected) =>
        Assert.Equal(expected, reader.Read(html)!.Html);

    [Theory]
    [InlineData("<h2>A</h2><h3>B</h3><p><strong>b</strong> <em>i</em> <u>u</u> <s>s</s> <code>c</code></p>")]
    [InlineData("<ul><li><p>one</p></li></ul><ol start=\"3\"><li><p>three</p></li></ol>")]
    [InlineData("<blockquote><p>quote</p></blockquote><pre><code>a &lt; b\n  c</code></pre><hr>")]
    [InlineData("<p><a href=\"https://example.com/a?b=1\">web</a> <a href=\"/pages/1/x\">page</a> <a href=\"mailto:a@example.com\">mail</a></p>")]
    [InlineData("<table><tbody><tr><th colspan=\"2\" rowspan=\"1\"><p>a</p></th></tr><tr><td colspan=\"1\" rowspan=\"1\"><p>b</p></td></tr></tbody></table>")]
    [InlineData("<aside data-kind=\"warning\"><p>Careful</p><ul><li><p>one</p></li></ul></aside>")]
    [InlineData("<p><mark data-color=\"yellow\">a <span data-color=\"red\">b</span></mark> <span data-color=\"gray\"><strong>c</strong></span></p>")]
    [InlineData("<p>a</p><img src=\"/files/12\" alt=\"The router\"><p>b</p>")]
    [InlineData("<img src=\"/files/1\" alt=\"\" width=\"5%\"><img src=\"/files/1\" alt=\"\" width=\"100%\">")]
    public void Everything_the_editor_makes_is_kept(string html) =>
        Assert.Equal(html, reader.Read(html)!.Html);

    [Theory]
    [InlineData("<h2>Reset</h2><p>Click</p>", "Reset\nClick")]
    [InlineData("<ul><li><p>one</p></li><li><p>two</p></li></ul>", "one\ntwo")]
    [InlineData("<table><tbody><tr><th>Name</th><th>IP</th></tr><tr><td>Router</td><td>10.0.0.1</td></tr></tbody></table>", "Name\nIP\nRouter\n10.0.0.1")]
    [InlineData("<aside data-kind=\"tip\">Tip</aside>after", "Tip\nafter")]
    [InlineData("<p>a<br>b</p>", "a\nb")]
    [InlineData("<p>nag-<strong>login</strong></p>", "nag-login")]
    [InlineData("<p>pass<mark data-color=\"yellow\">wo<span data-color=\"red\">rd</span></mark></p>", "password")]
    [InlineData("<p>1 &lt; 2 &amp; 3</p>", "1 < 2 & 3")]
    [InlineData("<p>a&nbsp;  b</p>", "a b")]
    [InlineData("<p>a</p><img src=\"/files/1\" alt=\"The router\"><p>b</p>", "a\nThe router\nb")]
    [InlineData("<p>seen</p><script>hidden</script>", "seen")]
    [InlineData("", "")]
    public void Plain_text_keeps_blocks_apart(string html, string expected) =>
        Assert.Equal(expected, reader.Read(html)!.PlainText);

    [Fact]
    public void Only_the_given_images_are_kept()
    {
        var content = reader.Read("<p>a</p><img src=\"/files/1\" alt=\"one\"><img src=\"/files/2\" alt=\"two\"><img src=\"/files/1\">")!;
        Assert.Equal([1L, 2L], content.ImageIds.Order());

        var kept = PageContentReader.KeepImages(content, new HashSet<long> { 2 });
        Assert.Equal(("<p>a</p><img src=\"/files/2\" alt=\"two\">", "a\ntwo"), (kept.Html, kept.PlainText));
        Assert.Equal([2L], kept.ImageIds);
    }

    [Fact]
    public void Html_nested_thousands_deep_is_refused() =>
        Assert.Null(reader.Read(string.Concat(Enumerable.Repeat("<div>", 100_000))));

    [Fact]
    public void Long_flat_page_is_accepted() =>
        Assert.NotNull(reader.Read(string.Concat(Enumerable.Repeat("<p>line</p>", 40_000))));
}
