using System.Net;
using System.Text.RegularExpressions;

namespace WikiNatin.IntegrationTests.App;

public class StyleguideTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Styleguide_shows_the_components_in_development()
    {
        await using var app = await postgres.StartAppAsync();

        var html = await app.CreateClient().GetStringAsync("/styleguide");

        Assert.Contains("class=\"panel\"", html);
        Assert.Contains("class=\"alert alert-success\"", html);
        Assert.Contains("class=\"alert alert-error\"", html);
    }

    [Fact]
    public async Task Every_icon_in_the_css_has_a_file_and_every_icon_shown_is_in_the_css()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var css = await client.GetStringAsync("/css/components.css");

        var shown = Regex.Matches(await client.GetStringAsync("/styleguide"), "class=\"icon (icon-[a-z0-9-]+)\"");
        Assert.NotEmpty(shown);
        Assert.All(shown, icon => Assert.Contains($".{icon.Groups[1].Value} {{", css));

        foreach (var file in Regex.Matches(css, @"\.\./icons/[a-z0-9-]+\.svg").Select(match => match.Value[2..]).Distinct())
        {
            Assert.Equal((file, HttpStatusCode.OK), (file, (await client.GetAsync(file)).StatusCode));
        }
    }

    [Fact]
    public async Task Styleguide_returns_404_in_production()
    {
        await using var app = await postgres.StartAppAsync(environment: "Production");

        var response = await app.CreateClient().GetAsync("/styleguide");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
