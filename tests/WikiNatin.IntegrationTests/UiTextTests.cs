using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using WikiNatin.Web;

namespace WikiNatin.IntegrationTests;

public class UiTextTests
{
    [Fact]
    public async Task Every_text_used_exists()
    {
        // Arrange
        await using var application = new TestApp();
        var webFolder = application.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var text = application.Services.GetRequiredService<IStringLocalizer<UiText>>();

        // Act: find each name in Text["..."] (pages) and ErrorMessage = "..." (forms).
        var names = Directory
            .EnumerateFiles(Path.Combine(webFolder, "Features"), "*.cs*", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "(?:Text\\[|ErrorMessage = )\"([^\"]+)\""))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();
        var missing = names.Where(name => text[name].ResourceNotFound).ToList();

        // Assert
        Assert.NotEmpty(names);
        Assert.Empty(missing);
    }
}
