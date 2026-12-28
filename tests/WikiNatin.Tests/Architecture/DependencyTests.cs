using System.Text.RegularExpressions;

namespace WikiNatin.Tests.Architecture;

// What may use what ("Between features" in docs/design/architecture.md).
public class DependencyTests
{
    // Two features that need each other. Add one only when splitting them makes both harder to understand.
    private static readonly (string, string)[] AllowedLoops =
    [
        ("Pages", "Templates"), // A template is made from a page, and a new page can start with one.
        ("Permissions", "Roles"), // Access is given to roles, and the page of a role shows its access.
    ];

    private static readonly IReadOnlyList<(string From, string To)> Uses =
        [.. SourceCode.Uses.SelectMany(file => file.Select(used => (file.Key, used)))
            .Where(use => !use.Key.StartsWith("Features/Styleguide/", StringComparison.Ordinal))]; // Shows parts of all of them.

    [Fact]
    public void Features_use_each_other_in_one_direction()
    {
        var uses = Uses
            .Select(use => (From: SourceCode.GetFeature(use.From), To: SourceCode.GetFeature(use.To)))
            .Where(use => use.From is not null && use.To is not null && use.From != use.To)
            .Distinct()
            .ToLookup(use => use.From!, use => use.To!);

        // Also through others: A uses B, B uses C, and C uses A.
        var loops = uses
            .SelectMany(feature => feature.Select(used => (From: feature.Key, To: used)))
            .Where(use => !AllowedLoops.Contains((use.From, use.To)) && !AllowedLoops.Contains((use.To, use.From)))
            .Where(use => CanReach(uses, use.To, use.From))
            .Select(use => $"{use.From} uses {use.To}, and {use.To} uses {use.From}, maybe through others");

        Assert.NotEmpty(uses);
        Assert.Empty(loops);
    }

    [Fact]
    public void Only_what_is_in_Shared_is_used_by_other_features()
    {
        var wrong = Uses
            .Where(use => SourceCode.GetFeature(use.To) is { } feature
                && feature != SourceCode.GetFeature(use.From)
                && !use.To.StartsWith($"Features/{feature}/Shared/", StringComparison.Ordinal)
                && use.From != "Infrastructure/ServerCommands.cs") // Runs one action, like a page does.
            .Select(use => $"{use.From} uses {use.To}");

        Assert.Empty(wrong);
    }

    // The page of such a folder is closed for others (Program.cs), so its handlers often don't check who calls them.
    [Fact]
    public void What_is_in_a_folder_for_Admin_is_only_used_there()
    {
        var program = File.ReadAllText(Path.Combine(SourceCode.WebFolder, "Program.cs"));
        var folders = Regex.Matches(program, "AuthorizeFolder\\(\"/([^\"]+)\"")
            .Select(match => $"Features/{match.Groups[1].Value}/")
            .ToList();

        var wrong =
            from folder in folders
            from use in Uses
            where use.To.StartsWith(folder, StringComparison.Ordinal)
                && !use.To.StartsWith($"{folder}Shared/", StringComparison.Ordinal)
                && !use.From.StartsWith(folder, StringComparison.Ordinal)
                && !use.From.EndsWith("Services.cs", StringComparison.Ordinal)
                && use.From != "Infrastructure/ServerCommands.cs" // Whoever can run it can also read the database.
            select $"{use.From} uses {use.To}";

        Assert.NotEmpty(folders);
        Assert.Empty(wrong);
    }

    [Fact]
    public void What_all_features_share_uses_no_feature()
    {
        var wrong = Uses
            .Where(use => (use.From.StartsWith("Infrastructure/", StringComparison.Ordinal)
                    || use.From.StartsWith("Features/Shared/", StringComparison.Ordinal))
                && SourceCode.GetFeature(use.To) is not null
                && use.From is not ("Features/Shared/_Layout.cshtml" or "Infrastructure/ServerCommands.cs"))
            .Select(use => $"{use.From} uses {use.To}");

        Assert.Empty(wrong);
    }

    [Fact]
    public void Pages_use_handlers_and_never_the_database_directly()
    {
        var pages = SourceCode.Files.Keys.Where(file => file.Contains(".cshtml", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(SourceCode.UsingDatabase);
        Assert.Empty(SourceCode.UsingDatabase.Intersect(pages));
    }

    private static bool CanReach(ILookup<string, string> uses, string from, string to)
    {
        var seen = new HashSet<string> { from };
        var waiting = new Stack<string>(seen);
        while (waiting.TryPop(out var next))
        {
            if (next == to)
            {
                return true;
            }

            foreach (var used in uses[next].Where(seen.Add))
            {
                waiting.Push(used);
            }
        }

        return false;
    }
}
