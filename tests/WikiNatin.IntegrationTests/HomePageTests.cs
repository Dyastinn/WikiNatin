using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WikiNatin.IntegrationTests;

public class HomePageTests
{
    [Fact]
    public async Task Home_page_shows_name_and_tagline()
    {
        // Arrange
        await using var application = new WebApplicationFactory<Program>();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync("/");
        var text = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h1>WikiNatin</h1>", text);
        Assert.Contains("<p>Para sa mga susunod</p>", text);
        Assert.Contains("<a href=\"/\">WikiNatin</a>", text);
    }

    [Theory]
    [InlineData("/css/tokens.css")]
    [InlineData("/css/base.css")]
    public async Task Css_files_are_served(string path)
    {
        // Arrange
        await using var application = new WebApplicationFactory<Program>();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync(path);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
