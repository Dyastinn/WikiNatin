using System.Text.RegularExpressions;

namespace WikiNatin.Tests.Architecture;

// Nobody should need help to read a file. The limits have room above what is normal here. Split what gets too long into
// parts with a name, and don't just move lines away.
public class SizeTests
{
    private const int MaxLinesInFile = 250;
    private const int MaxLinesInMethod = 60;
    private const int MaxLineLength = 150;

    private static readonly IEnumerable<KeyValuePair<string, string>> Files =
        SourceCode.Files.Where(file => file.Key.EndsWith(".cs", StringComparison.Ordinal));

    [Fact]
    public void Files_are_not_too_long() =>
        Assert.DoesNotContain(
            Files.Select(file => (file.Key, Lines: file.Value.Count(letter => letter == '\n'))),
            file => file.Lines > MaxLinesInFile);

    [Fact]
    public void Lines_are_not_too_long() =>
        Assert.Empty(Files.SelectMany(file => file.Value.Split('\n')
            .Where(line => line.TrimEnd().Length > MaxLineLength)
            .Select(line => $"{file.Key}: {line.Trim()}")));

    // SQL doesn't count, because one query can't be split.
    [Fact]
    public void Methods_are_not_too_long()
    {
        var methods = Files.SelectMany(file => Regex
            .Matches(Regex.Replace(file.Value, "\"\"\".*?\"\"\"", "", RegexOptions.Singleline), @"^    \{\r?\n(.*?)^    \}", RegexOptions.Singleline | RegexOptions.Multiline)
            .Select(match => (file.Key, Lines: match.Groups[1].Value.Count(letter => letter == '\n'))));

        Assert.NotEmpty(methods);
        Assert.DoesNotContain(methods, method => method.Lines > MaxLinesInMethod);
    }
}
