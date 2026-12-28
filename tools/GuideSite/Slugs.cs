using System.Text.RegularExpressions;

namespace WikiNatin.GuideSite;

public static partial class Slugs
{
    // The address of a name on the site, and of a heading in the app: "2. Get WikiNatin" is "2-get-wikinatin".
    public static string From(string name) => Other().Replace(name.ToLowerInvariant(), "-").Trim('-');

    // The address GitHub gives a heading, as the links in docs/ have it: "2. Install .NET" is "2-install-net".
    public static string FromOnGitHub(string heading) => NotKept().Replace(heading.ToLowerInvariant(), "").Replace(' ', '-');

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex Other();

    [GeneratedRegex(@"[^\p{L}\p{N} _-]")]
    private static partial Regex NotKept();
}
