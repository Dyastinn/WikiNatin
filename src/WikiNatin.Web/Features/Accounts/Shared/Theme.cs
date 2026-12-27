namespace WikiNatin.Web.Features.Accounts;

// Light or dark, in a cookie: it is about the screen someone looks at, so each device has its own, also before signing in.
// Without a choice, the wiki does what the device does (tokens.css).
public static class Theme
{
    private const string Cookie = "theme";

    public static IReadOnlyList<string> Choices { get; } = ["light", "dark"];

    // Null without a choice. A cookie can be changed by hand, so only a known one counts.
    public static string? Read(HttpRequest request) => Choices.FirstOrDefault(choice => choice == request.Cookies[Cookie]);

    public static void Save(HttpResponse response, string? theme)
    {
        if (theme is null || !Choices.Contains(theme))
        {
            response.Cookies.Delete(Cookie);
            return;
        }

        response.Cookies.Append(Cookie, theme, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            MaxAge = TimeSpan.FromDays(365),
            SameSite = SameSiteMode.Lax,
        });
    }
}
