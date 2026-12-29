using System.Reflection;

namespace WikiNatin.Web.Infrastructure;

// The version from Directory.Build.props and the start of the commit it was built from, such as "0.1.0 (57078d7)".
public static class AppVersion
{
    private const int CommitLength = 7;

    private static readonly string Built =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    public static string Text { get; } = Format(Built);

    // Only the numbers, such as "0.1.0", to compare it with another version.
    public static string Number { get; } = Built.Split('+', '-')[0];

    // The build writes "0.1.0+" and the whole commit, or only "0.1.0" when it can't find the commit.
    public static string Format(string version) =>
        version.Split('+') is [var number, { Length: >= CommitLength } commit]
            ? $"{number} ({commit[..CommitLength]})"
            : version;
}
