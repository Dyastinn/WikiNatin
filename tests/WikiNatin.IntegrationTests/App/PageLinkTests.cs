using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.App;

public class PageLinkTests
{
    // ASP.NET shows a link to a page that doesn't exist as an empty link, without an error.
    [Fact]
    public async Task Every_linked_page_exists()
    {
        await using var app = new TestApp();
        var webFolder = app.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var features = Path.Combine(webFolder, "Features");

        var links = Directory
            .EnumerateFiles(features, "*.cs*", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(
                File.ReadAllText(file), "(?:asp-page=|RedirectToPage\\(|Url\\.Page\\()\"([^\"]+)\""))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();

        Assert.NotEmpty(links);
        Assert.All(links, link => Assert.True(File.Exists($"{features}{link}.cshtml"), $"No page {link}"));
    }
}
