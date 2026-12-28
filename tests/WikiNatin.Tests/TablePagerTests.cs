using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Tests;

public class TablePagerTests
{
    [Theory]
    [InlineData(1, 0, "1")]
    [InlineData(1, 25, "1")]
    [InlineData(1, 26, "1 2")]
    [InlineData(1, 250, "1 2 … 10")]
    [InlineData(3, 250, "1 2 3 4 … 10")]
    [InlineData(5, 250, "1 … 4 5 6 … 10")]
    [InlineData(10, 250, "1 … 9 10")]
    public void Pages_around_this_one_are_shown(int page, int total, string expected) =>
        Assert.Equal(expected, string.Join(' ', new TablePager(new CountedList<string>([], page, 25, total), null)
            .GetPages().Select(number => number?.ToString() ?? "…")));

    [Theory]
    [InlineData(null, 10)]
    [InlineData("50", 50)]
    [InlineData("all", 1000)]
    [InlineData("1000", 10)]
    [InlineData("-1", 10)]
    [InlineData("99999999999", 10)]
    public void Only_the_choices_give_another_size(string? value, int expected) =>
        Assert.Equal(expected, TableSize.Parse(value));
}
