using System.Globalization;
using System.Xml;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCollectionOrderer("WikiNatin.IntegrationTests.RunOrder", "WikiNatin.IntegrationTests")]
[assembly: TestCaseOrderer("WikiNatin.IntegrationTests.RunOrder", "WikiNatin.IntegrationTests")]

namespace WikiNatin.IntegrationTests;

// What failed in the last run goes first, so you see it right away. Then what didn't run for the longest time, and among
// those the slowest, because a slow class that starts last makes everyone wait. It comes from the results that every run
// leaves in tests/TestResults (test.runsettings). Without them, xUnit's own order stays. Tests may never need an order.
public sealed class RunOrder : ITestCollectionOrderer, ITestCaseOrderer
{
    private const int FilesToRead = 40; // One for each test project in a run. tests/run.sh keeps as many.

    private static readonly Lazy<IReadOnlyDictionary<string, Past>> History = new(Read);

    // For each class, from the tests it still has.
    private static readonly Lazy<IReadOnlyDictionary<string, Past>> Classes = new(() => History.Value
        .Where(test => Exists(test.Key))
        .GroupBy(test => GetClass(test.Key))
        .ToDictionary(tests => tests.Key, tests => new Past(
            tests.Any(test => test.Value.Failed), tests.Max(test => test.Value.RunsAgo), tests.Sum(test => test.Value.Seconds))));

    // Every class is a collection of its own.
    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections) =>
        Order(testCollections, collection => collection.DisplayName.Split(' ')[^1], Classes.Value);

    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases)
        where TTestCase : ITestCase => Order(testCases, test => test.DisplayName, History.Value);

    private static IEnumerable<T> Order<T>(IEnumerable<T> items, Func<T, string> getName, IReadOnlyDictionary<string, Past> history)
    {
        var never = new Past(false, int.MaxValue, 0);
        return history.Count == 0
            ? items
            : items
                .Select(item => (Item: item, Past: history.GetValueOrDefault(getName(item), never)))
                .OrderByDescending(item => item.Past.Failed)
                .ThenByDescending(item => item.Past.RunsAgo)
                .ThenByDescending(item => item.Past.Seconds)
                .Select(item => item.Item);
    }

    // Otherwise a failed test that was renamed keeps its class first.
    private static bool Exists(string test)
    {
        var name = test.Split('(')[0];
        var type = GetClass(test);

        // A test with a name of its own has no class in it.
        return type.Length > 0 && typeof(RunOrder).Assembly.GetType(type)?.GetMethods()
            .Any(method => method.Name == name[(name.LastIndexOf('.') + 1)..]) == true;
    }

    private static string GetClass(string test)
    {
        var name = test.Split('(')[0];
        return name[..Math.Max(name.LastIndexOf('.'), 0)];
    }

    // The newest result of each test.
    private static Dictionary<string, Past> Read()
    {
        var tests = new Dictionary<string, Past>();
        FileInfo[] files = [];
        Try(() => files = FindFolder()?.GetFiles("*.trx") ?? []);
        foreach (var (file, runsAgo) in files.OrderByDescending(file => file.LastWriteTimeUtc).Take(FilesToRead).Select((file, index) => (file, index)))
        {
            Try(() => ReadFile(file, runsAgo, tests));
        }

        return tests;
    }

    private static void ReadFile(FileInfo file, int runsAgo, Dictionary<string, Past> tests)
    {
        using var reader = XmlReader.Create(file.FullName);
        while (reader.ReadToFollowing("UnitTestResult"))
        {
            var name = reader.GetAttribute("testName") ?? "";
            var time = TimeSpan.TryParse(reader.GetAttribute("duration"), CultureInfo.InvariantCulture, out var value) ? value : default;
            var past = new Past(reader.GetAttribute("outcome") == "Failed", runsAgo, time.TotalSeconds);

            // Two tests of one run can have the same name, because long values are cut.
            if (!tests.TryAdd(name, past) && past.Failed && tests[name].RunsAgo == runsAgo)
            {
                tests[name] = past;
            }
        }
    }

    // The order is only a help. No folder, half a file from a run that was stopped, or one of someone else must not stop the
    // tests, and xUnit runs none of them when this fails.
    private static void Try(Action read)
    {
        try
        {
            read();
        }
        catch (Exception error) when (error is XmlException or IOException or UnauthorizedAccessException)
        {
        }
    }

    private static DirectoryInfo? FindFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "test.runsettings")))
            {
                return new DirectoryInfo(Path.Combine(folder.FullName, "TestResults"));
            }
        }

        return null;
    }

    private record Past(bool Failed, int RunsAgo, double Seconds);
}
