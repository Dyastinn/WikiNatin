using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.App;

public class FeatureFolderTests
{
    // Such as Sections/Queries/GetSection.cs. The query or command of one action is in the folder of that action.
    [Fact]
    public async Task Shared_queries_and_commands_are_in_their_folders()
    {
        await using var app = new TestApp();
        var webFolder = app.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        var files = Directory.GetDirectories(Path.Combine(webFolder, "Features"))
            .SelectMany(feature => Directory.EnumerateFiles(feature, "*.cs")
                .Concat(FindFiles(feature, "Queries"))
                .Concat(FindFiles(feature, "Commands")))
            .Select(file => (Path: file, Folder: Path.GetFileName(Path.GetDirectoryName(file)), Code: File.ReadAllText(file)))
            .ToList();

        Assert.Contains(files, file => file.Folder == "Queries");
        Assert.Contains(files, file => file.Folder == "Commands");
        Assert.All(files, file => Assert.True(IsInPlace(file.Folder, file.Code), $"{file.Path} is in the wrong folder"));
    }

    [Fact]
    public async Task Shared_partials_are_in_their_folder()
    {
        await using var app = new TestApp();
        var webFolder = app.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        // Shared has its own folders, and the layout.
        var features = Directory.GetDirectories(Path.Combine(webFolder, "Features"))
            .Where(feature => Path.GetFileName(feature) != "Shared")
            .ToList();

        Assert.NotEmpty(features.SelectMany(feature => FindFiles(feature, "Partials")));
        Assert.Empty(features.SelectMany(feature => Directory.EnumerateFiles(feature, "_*.cshtml")));
    }

    private static IEnumerable<string> FindFiles(string feature, string folder)
    {
        var path = Path.Combine(feature, folder);
        return Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories) : [];
    }

    private static bool IsInPlace(string? folder, string code) => folder switch
    {
        "Queries" => Regex.IsMatch(code, @"class \w+Handler\b") && !Regex.IsMatch(code, @"record \w+Command\b"),
        "Commands" => !Regex.IsMatch(code, @"record \w+Query\b"),
        _ => !Regex.IsMatch(code, @"class \w+Handler\b"),
    };
}
