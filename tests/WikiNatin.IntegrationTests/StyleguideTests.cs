using System.Net;

namespace WikiNatin.IntegrationTests;

public class StyleguideTests
{
    [Fact]
    public async Task Styleguide_shows_the_components_in_development()
    {
        await using var app = new TestApp();

        var html = await app.CreateClient().GetStringAsync("/styleguide");

        Assert.Contains("class=\"panel\"", html);
        Assert.Contains("class=\"alert alert-success\"", html);
        Assert.Contains("class=\"alert alert-error\"", html);
    }

    [Fact]
    public async Task Styleguide_returns_404_in_production()
    {
        await using var app = new TestApp(environment: "Production");

        var response = await app.CreateClient().GetAsync("/styleguide");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
