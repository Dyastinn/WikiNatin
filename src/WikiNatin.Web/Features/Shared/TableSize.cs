namespace WikiNatin.Web.Features.Shared;

// How many rows a table shows, chosen under it and kept in the address as ?size=50.
public static class TableSize
{
    public const int Default = 10;

    // More rows at once make the browser slow, so with more than this, "all" also gets page numbers.
    public const int All = 1000;

    public static readonly IReadOnlyList<int> Choices = [Default, 25, 50, 100, All];

    // Anything that isn't a choice gives the default, so nobody can ask for a million rows.
    public static int Parse(string? value) => Choices.FirstOrDefault(size => ToValue(size) == value, Default);

    public static string ToValue(int size) => size == All ? "all" : $"{size}";
}
