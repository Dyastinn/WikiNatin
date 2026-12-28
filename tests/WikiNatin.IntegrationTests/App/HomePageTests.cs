using System.Net;

namespace WikiNatin.IntegrationTests.App;

public class HomePageTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Home_page_shows_name_and_tagline()
    {
        // Arrange
        await using var application = await postgres.StartAppAsync();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync("/");
        var text = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(">WikiNatin</h1>", text);
        Assert.Contains("<p>Para sa mga susunod</p>", text);
        Assert.Contains("href=\"/\">WikiNatin</a>", text);
        Assert.Contains("aria-current=\"true\"", text);
        Assert.Contains("rel=\"icon\" href=\"/favicon.svg\"", text);
    }

    [Theory]
    [InlineData("/css/tokens.css")]
    [InlineData("/css/base.css")]
    [InlineData("/css/components.css")]
    [InlineData("/css/editor.css")]
    [InlineData("/fonts/inter/InterVariable.woff2")]
    [InlineData("/favicon.svg")]
    [InlineData("/icons/library.svg")]
    [InlineData("/icons/plus.svg")]
    public async Task Css_font_and_icon_files_are_served(string path)
    {
        // Arrange
        await using var application = new TestApp();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync(path);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
