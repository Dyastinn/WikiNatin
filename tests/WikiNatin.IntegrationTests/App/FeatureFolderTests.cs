using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.App;

// The folders of a feature ("Slices and CQRS" in docs/design/architecture.md).
public class FeatureFolderTests
{
    [Fact]
    public async Task Every_file_is_in_the_right_folder()
    {
        await using var app = new TestApp();
        var webFolder = app.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var features = Path.Combine(webFolder, "Features");

        // Such as Sections/Shared/Queries/GetSection.cs. The Shared of all features has folders of its own.
        var files = Directory.EnumerateFiles(features, "*.cs*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(features, file).Replace('\\', '/'))
            .Where(file => file.Contains('/') && !file.StartsWith("Shared/"))
            .ToList();

        Assert.Contains(files, file => file.Contains("/Shared/Queries/"));
        Assert.Contains(files, file => file.Contains("/Shared/Commands/"));
        Assert.Contains(files, file => file.Contains("/Shared/Partials/"));
        var misplaced = files.Where(file => !IsInPlace(file, File.ReadAllText(Path.Combine(features, file)))).ToList();
        Assert.Empty(misplaced);
    }

    private static bool IsInPlace(string file, string code)
    {
        var name = Path.GetFileName(file);
        var isHandler = Regex.IsMatch(code, @"class \w+Handler\b");
        return file.Split('/')[1..^1] switch
        {
            // The styleguide has no actions, so its page is here.
            [] => name.EndsWith("Services.cs") || (Regex.IsMatch(name, @"\.cshtml(\.cs)?$") && !name.StartsWith('_')),
            ["Shared"] => !isHandler && !name.EndsWith(".cshtml"),
            ["Shared", "Queries"] => isHandler && !Regex.IsMatch(code, @"record \w+Command\b"),
            ["Shared", "Commands"] => name.EndsWith(".cs") && !Regex.IsMatch(code, @"record \w+Query\b"),
            ["Shared", "Partials"] => !isHandler,
            ["Shared", ..] or ["Queries" or "Commands" or "Partials", ..] => false,
            _ => true,
        };
    }
}
