using System.Text.RegularExpressions;

namespace WikiNatin.Tests.Architecture;

// How the code uses the database, and shows what comes out of it ("Code rules" in docs/design/architecture.md).
public class DataTests
{
    private const string Changes =
        @"\.(SaveChanges|ExecuteUpdate|ExecuteDelete|ExecuteSql)(Async)?\(|\b(INSERT INTO|DELETE FROM)\b|\bUPDATE \w+ SET\b";

    // Can show or delete what someone else deleted, or can't view. Each of these checks access itself, or shows nothing.
    private static readonly string[] SeeingDeleted =
    [
        "Features/Comments/Add/AddComment.cs",
        "Features/Comments/Shared/Queries/ListComments.cs",
        "Features/Files/Shared/Commands/PutFiles.cs",
        "Features/Files/Shared/ViewableFiles.cs",
        "Features/RecycleBin/Expire/DeleteExpired.cs",
        "Features/RecycleBin/List/ListDeleted.cs",
        "Features/RecycleBin/Restore/Restore.cs",
        "Features/RecycleBin/Settings/SaveRecycleBinSettings.cs",
        "Features/Sections/Move/MoveItem.cs",
        "Features/Spaces/Delete/DeleteSpace.cs",
        "Features/Spaces/Shared/Commands/SpaceSlugSaver.cs",
        "Features/Tags/Shared/Commands/DeleteUnusedTags.cs",
    ];

    // They show the text of a page, which PageContentReader cleaned before it was saved.
    private static readonly string[] ShowingHtml =
    [
        "Features/Pages/History/Revision.cshtml",
        "Features/Pages/View/View.cshtml",
    ];

    [Fact]
    public void Queries_never_change_data()
    {
        // A handler with a command changes data. So does everything in Shared/Commands/.
        var handlers = SourceCode.Files.Where(file => Regex.IsMatch(file.Value, @"class \w+Handler\b")).ToList();
        var commands = handlers
            .Where(file => file.Key.Contains("/Shared/Commands/", StringComparison.Ordinal)
                || Regex.IsMatch(file.Value, @"Handle(Async)?\(\s*\w+Command "))
            .Select(file => file.Key)
            .ToHashSet();
        var queries = handlers.Where(file => !commands.Contains(file.Key)).ToList();

        Assert.NotEmpty(commands);
        Assert.NotEmpty(queries);
        Assert.Empty(queries.Where(file => Regex.IsMatch(file.Value, Changes)).Select(file => file.Key));
        Assert.Empty(queries.SelectMany(file => SourceCode.Uses[file.Key]
            .Where(commands.Contains)
            .Select(used => $"{file.Key} uses {used}")));
    }

    // With {...} in SqlQuery or ExecuteSql, a value is a parameter. In the methods with Raw, it becomes a part of the SQL.
    [Fact]
    public void Values_never_become_a_part_of_the_sql() =>
        Assert.Empty(FilesWith(@"SqlRaw\b|SqlQueryRaw\b|SqlRawAsync\b|DbCommand\b|NpgsqlCommand\b|CommandText\b"));

    [Fact]
    public void Only_a_few_files_see_what_is_deleted() => Assert.Equal(SeeingDeleted, FilesWith(@"IgnoreQueryFilters\("));

    [Fact]
    public void Only_the_text_of_a_page_is_shown_as_html() => Assert.Equal(ShowingHtml, FilesWith(@"Html\.Raw\(|new HtmlString\("));

    private static IEnumerable<string> FilesWith(string pattern) => SourceCode.Files
        .Where(file => Regex.IsMatch(file.Value, pattern))
        .Select(file => file.Key)
        .Order(StringComparer.Ordinal);
}
