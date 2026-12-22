using WikiNatin.Web.Features.Pages;

namespace WikiNatin.Tests;

public class PageContentReaderTests
{
    private readonly PageContentReader reader = new();

    [Theory]
    [InlineData("<p>Hi</p><script>alert(1)</script>", "<p>Hi</p>")]
    [InlineData("<p onclick=\"alert(1)\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<img src=\"x\" onerror=\"alert(1)\">", "")]
    [InlineData("<a href=\"javascript:alert(1)\">link</a>", "<a>link</a>")]
    [InlineData("<a href=\"&#106;avascript:alert(1)\">link</a>", "<a>link</a>")]
    [InlineData("<a href=\"data:text/html,x\">link</a>", "<a>link</a>")]
    [InlineData("<p style=\"position:fixed\" class=\"button\" id=\"x\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<svg><script>alert(1)</script></svg>", "")]
    [InlineData("<iframe src=\"https://example.com\"></iframe>", "")]
    [InlineData("<form action=\"/x\"><input name=\"a\"></form>", "")]
    [InlineData("<style>body{display:none}</style><p>Hi</p>", "<p>Hi</p>")]
    public void Dangerous_html_is_removed(string html, string expected) =>
        Assert.Equal(expected, reader.Read(html)!.Html);

    [Theory]
    [InlineData("<h2>A</h2><h3>B</h3><p><strong>b</strong> <em>i</em> <u>u</u> <s>s</s> <code>c</code></p>")]
    [InlineData("<ul><li><p>one</p></li></ul><ol start=\"3\"><li><p>three</p></li></ol>")]
    [InlineData("<blockquote><p>quote</p></blockquote><pre><code>a &lt; b\n  c</code></pre><hr>")]
    [InlineData("<p><a href=\"https://example.com/a?b=1\">web</a> <a href=\"/pages/1/x\">page</a> <a href=\"mailto:a@example.com\">mail</a></p>")]
    public void Everything_the_editor_makes_is_kept(string html) =>
        Assert.Equal(html, reader.Read(html)!.Html);

    [Theory]
    [InlineData("<h2>Reset</h2><p>Click</p>", "Reset\nClick")]
    [InlineData("<ul><li><p>one</p></li><li><p>two</p></li></ul>", "one\ntwo")]
    [InlineData("<p>a<br>b</p>", "a\nb")]
    [InlineData("<p>nag-<strong>login</strong></p>", "nag-login")]
    [InlineData("<p>1 &lt; 2 &amp; 3</p>", "1 < 2 & 3")]
    [InlineData("<p>a&nbsp;  b</p>", "a b")]
    [InlineData("<p>seen</p><script>hidden</script>", "seen")]
    [InlineData("", "")]
    public void Plain_text_keeps_blocks_apart(string html, string expected) =>
        Assert.Equal(expected, reader.Read(html)!.PlainText);

    [Fact]
    public void Html_nested_thousands_deep_is_refused() =>
        Assert.Null(reader.Read(string.Concat(Enumerable.Repeat("<div>", 100_000))));

    [Fact]
    public void Long_flat_page_is_accepted() =>
        Assert.NotNull(reader.Read(string.Concat(Enumerable.Repeat("<p>line</p>", 40_000))));
}
