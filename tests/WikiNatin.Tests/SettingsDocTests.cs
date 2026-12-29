using System.Text.RegularExpressions;
using WikiNatin.Tests.Architecture;

namespace WikiNatin.Tests;

public class SettingsDocTests
{
    // Otherwise a new setting is easily forgotten in the list that people read.
    [Theory]
    [InlineData("compose.yaml", @"\$\{([A-Z_]+)")]
    [InlineData(".env.example", @"(?m)^#? ?([A-Z_]+)=")]
    [InlineData("linux/wikinatin.env", @"(?m)^#? ?([A-Za-z_]+)=")]
    [InlineData("windows/wikinatin.ini", @"(?m)^;? ?([A-Za-z:]+)=")]
    public void Every_setting_is_in_the_list(string file, string pattern)
    {
        var list = File.ReadAllText(Path.Combine(SourceCode.Repository, "docs/settings.md"));
        var names = Regex.Matches(File.ReadAllText(Path.Combine(SourceCode.Repository, file)), pattern)
            .Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(names);
        Assert.DoesNotContain(names, name => !Regex.IsMatch(list, $"`{Regex.Escape(name)}[`=]"));
    }
}
