using System.Security.Claims;

namespace WikiNatin.Web.Features.Accounts;

// Who the company says someone is. Id never changes and is never given to someone else, but an email can be.
public record CompanyAccount(string Id, string Email)
{
    // Null when it has no email, or one that the service doesn't vouch for. Then anyone could have typed it there.
    public static CompanyAccount? Read(ClaimsPrincipal principal, string authority)
    {
        var id = principal.FindFirstValue("sub");
        var email = principal.FindFirstValue("email")?.Trim();
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(email))
        {
            return null;
        }

        if (string.Equals(principal.FindFirstValue("email_verified"), "false", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var host = new Uri(authority).Host;
        return IsPrivateGoogle(principal, host) || IsMicrosoftGuest(principal, host) ? null : new CompanyAccount(id, email);
    }

    // Anyone can make a private Google account with the email of their work, and keep it after they leave. Only an account
    // that a company manages has "hd".
    private static bool IsPrivateGoogle(ClaimsPrincipal principal, string host) =>
        host == "accounts.google.com" && principal.FindFirstValue("hd") is null;

    // The email of a guest can come from their own company, which can fill in any email there, also one of a colleague here.
    // "idp" says where someone really signed in, and "tid" is the company of this wiki.
    private static bool IsMicrosoftGuest(ClaimsPrincipal principal, string host) =>
        host.Contains("microsoftonline", StringComparison.Ordinal)
        && principal.FindFirstValue("idp") is { } idp
        && !(principal.FindFirstValue("tid") is { } tenant && idp.Contains(tenant, StringComparison.OrdinalIgnoreCase));
}
