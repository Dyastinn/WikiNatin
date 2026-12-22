using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace WikiNatin.IntegrationTests.App;

public class UiTextTests
{
    [Fact]
    public async Task Every_text_used_exists()
    {
        // Arrange
        await using var application = new TestApp();
        var webFolder = application.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var text = application.Services.GetRequiredService<IStringLocalizer>();

        // Act: find each name in Text["..."] (pages), ErrorMessage = "..." (forms) and ShowMessage("...").
        var names = Directory
            .EnumerateFiles(Path.Combine(webFolder, "Features"), "*.cs*", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "(?:Text\\[|ErrorMessage = |ShowMessage\\()\"([^\"]+)\""))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();
        var missing = names.Where(name => text[name].ResourceNotFound).ToList();

        // Assert
        Assert.NotEmpty(names);
        Assert.Empty(missing);
    }

    [Fact]
    public async Task Every_text_is_in_the_file_of_its_feature()
    {
        await using var application = new TestApp();
        var webFolder = application.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        var files = Directory.GetFiles(webFolder, "*Text.resx", SearchOption.AllDirectories);

        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var feature = Path.GetFileName(file)[..^"Text.resx".Length];
            Assert.All(
                Regex.Matches(File.ReadAllText(file), "<data name=\"([^\"]+)\""),
                name => Assert.StartsWith(feature + ".", name.Groups[1].Value));
        }
    }
}
