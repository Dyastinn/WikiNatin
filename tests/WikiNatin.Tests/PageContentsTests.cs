using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Pages;

namespace WikiNatin.Tests;

public class PageContentsTests
{
    [Fact]
    public void Each_heading_gets_its_own_id_and_the_text_stays()
    {
        var contents = PageContents.From(
            "<p>a &lt;b&gt;</p><h3>First <mark data-color=\"red\">step</mark></h3><h4>Año 2026!</h4><h3>First  step</h3><h3></h3><h3>文書</h3>");

        Assert.Equal(
            "<p>a &lt;b&gt;</p><h3 id=\"h-first-step\">First <mark data-color=\"red\">step</mark></h3><h4 id=\"h-ano-2026\">Año 2026!</h4>"
            + "<h3 id=\"h-first-step-2\">First  step</h3><h3></h3><h3 id=\"h-heading\">文書</h3>",
            contents.Html);
        Assert.Equal(
            [
                new("h-first-step", "First step", 1), new("h-ano-2026", "Año 2026!", 2),
                new("h-first-step-2", "First step", 1), new PageHeading("h-heading", "文書", 1),
            ],
            contents.Headings);
    }

    [Fact]
    public void Text_without_headings_is_not_changed() =>
        Assert.Equal(("<p>a<br>b</p>", 0), (PageContents.From("<p>a<br>b</p>").Html, PageContents.From("<p>a<br>b</p>").Headings.Count));
}
