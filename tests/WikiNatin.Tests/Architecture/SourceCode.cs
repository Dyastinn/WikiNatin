using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

namespace WikiNatin.Tests.Architecture;

// The files of the app, and which file uses which. The tests in this folder check the rules in docs/design/architecture.md
// with it.
public static partial class SourceCode
{
    public static string Repository { get; } = FindRepository();

    public static string WebFolder { get; } = Path.Combine(Repository, "src", "WikiNatin.Web");

    // The text of every file, by its path from src/WikiNatin.Web, such as Features/Tags/View/View.cshtml. Without the lines
    // that are only a comment.
    public static IReadOnlyDictionary<string, string> Files { get; }

    // By file, the other files it uses. Comes from the compiled code, so it also sees what a method uses.
    public static ILookup<string, string> Uses { get; }

    // The files that use the database directly.
    public static IReadOnlySet<string> UsingDatabase { get; }

    static SourceCode()
    {
        Files = ReadFiles();
        (Uses, UsingDatabase) = FindUses();
    }

    // The first folder in Features/, such as Tags. Null for what is in no feature: the home and error pages, the layout and
    // components that all features share, and Infrastructure/.
    public static string? GetFeature(string file) =>
        file.Split('/') is ["Features", var feature, _, ..] && feature != "Shared" ? feature : null;

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "WikiNatin.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The tests don't run inside the repository.");
        }

        return folder.FullName;
    }

    private static Dictionary<string, string> ReadFiles() =>
        new[] { "Features", "Infrastructure" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(WebFolder, folder), "*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".cshtml", StringComparison.Ordinal))
            .ToDictionary(
                file => Path.GetRelativePath(WebFolder, file).Replace('\\', '/'),
                file => CommentLine().Replace(File.ReadAllText(file), ""));

    private static (ILookup<string, string> Uses, IReadOnlySet<string> UsingDatabase) FindUses()
    {
        var uses = new HashSet<(string From, string To)>();
        var usingDatabase = new HashSet<string>();
        var fileOfClass = Files
            .Where(file => file.Key.EndsWith(".cs", StringComparison.Ordinal))
            .SelectMany(file => ClassName().Matches(file.Value)
                .Select(match => (Name: $"{Namespace().Match(file.Value).Groups[1].Value}.{match.Groups[1].Value}", file.Key)))
            .Distinct() // CountedList and CountedList<T> are in one file.
            .ToDictionary(found => found.Name, found => found.Key);

        // The class that .NET makes of Features/Tags/View/View.cshtml ends with Features_Tags_View_View.
        foreach (var view in Files.Keys.Where(file => file.EndsWith(".cshtml", StringComparison.Ordinal)))
        {
            fileOfClass.Add($"AspNetCoreGeneratedDocument.{view[..^".cshtml".Length].Replace('/', '_')}", view);
        }

        var code = new ArchLoader().LoadAssemblies(typeof(Program).Assembly).Build();
        foreach (var type in code.Types)
        {
            if (FindFile(type) is not { } from)
            {
                continue;
            }

            foreach (var used in type.Dependencies.Select(dependency => dependency.Target))
            {
                if (used.FullName == "WikiNatin.Data.WikiDbContext")
                {
                    usingDatabase.Add(from);
                }
                else if (FindFile(used) is { } to && to != from)
                {
                    uses.Add((from, to));
                }
            }
        }

        // <partial name="Tags/Shared/Partials/_TagList" /> is only text, so the compiled code doesn't have it.
        foreach (var (file, text) in Files)
        {
            foreach (var partial in PartialName().Matches(text).Select(match => $"Features/{match.Groups[1].Value}.cshtml"))
            {
                if (Files.ContainsKey(partial) && partial != file)
                {
                    uses.Add((file, partial));
                }
            }
        }

        return (uses.ToLookup(use => use.From, use => use.To), usingDatabase);

        // A class inside another one is in the same file. That includes the ones .NET makes for async methods.
        string? FindFile(IType type) => fileOfClass.GetValueOrDefault(type.FullName.Split('+', '/', '`')[0]);
    }

    [GeneratedRegex(@"(?m)^\s*(//|@\*).*$")]
    private static partial Regex CommentLine();

    [GeneratedRegex(@"(?m)^(?:public|internal) (?:sealed |static |abstract |partial |readonly )*(?:class|record struct|record|enum|interface|struct) (\w+)")]
    private static partial Regex ClassName();

    [GeneratedRegex(@"(?m)^namespace ([\w.]+);")]
    private static partial Regex Namespace();

    [GeneratedRegex("<partial name=\"([^\"]+)\"")]
    private static partial Regex PartialName();
}
