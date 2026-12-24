using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Shared;

// A short message that something worked, shown once on the page that opens next (_Layout.cshtml). It is in a cookie with the
// address of that page, so another tab that opens at the same moment doesn't take it.
public static class Messages
{
    private const string Cookie = "Message";

    // The name of a text, such as "Pages.Saved", and what goes in its {0}. The page has to redirect after it.
    public static void ShowMessage(this PageModel page, string textName, string value = "") =>
        page.Response.OnStarting(() =>
        {
            var address = page.Response.Headers.Location.ToString().Split('?', '#')[0];
            if (address.StartsWith('/'))
            {
                page.Response.Cookies.Append(Cookie, $"{textName} {address} {value}", Options(address, page.Request.IsHttps));
            }

            return Task.CompletedTask;
        });

    // The name of the text and its value, only the first time. Whoever calls it has to look for the text, because a browser
    // can send anything.
    public static (string TextName, string Value)? TakeMessage(this HttpContext context)
    {
        var parts = context.Request.Cookies[Cookie]?.Split(' ', 3);
        if (parts is not [var textName, ['/', ..] address, var value]
            || address.Contains("%00", StringComparison.Ordinal) // .NET refuses to read that.
            || PathString.FromUriComponent(address) != context.Request.PathBase + context.Request.Path)
        {
            return null;
        }

        context.Response.Cookies.Delete(Cookie, Options(address, context.Request.IsHttps));
        return (textName, value);
    }

    // The browser sends it to this address and what is under it, and forgets it if that page never opens.
    private static CookieOptions Options(string address, bool isHttps) => new()
    {
        Path = address,
        HttpOnly = true,
        IsEssential = true,
        Secure = isHttps,
        SameSite = SameSiteMode.Lax,
        MaxAge = TimeSpan.FromMinutes(1),
    };
}
