using System.Globalization;

namespace WikiNatin.Web.Features.Navigation;

// The sections a person has open in the sidebar. sidebar.js keeps them in a cookie, so the next page can
// come from the server with the same sections open.
public static class OpenSections
{
    // The same limit as in sidebar.js. A cookie can be changed by hand, so it is checked here too.
    private const int Limit = 50;

    public static IReadOnlyList<long> Read(HttpRequest request)
    {
        var ids = new List<long>();
        foreach (var part in (request.Cookies["open-sections"] ?? "").Split('.', Limit + 1).Take(Limit))
        {
            if (long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }
}
