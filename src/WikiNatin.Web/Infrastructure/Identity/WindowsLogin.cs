using System.Security.Claims;
using System.Security.Principal;

namespace WikiNatin.Web.Infrastructure;

// The setting "WindowsLogin": people sign in with their Windows account, from the Active Directory of the company. Only in
// IIS, because IIS asks the browser who someone is. The wiki never gets the password.
public record WindowsLoginSettings(bool IsOn);

public static class WindowsLogin
{
    // What IIS calls it. It is only there when Windows authentication is on for the site.
    public const string Scheme = "Windows";

    // In user_logins, before the id of the Windows account.
    public const string Provider = "Windows";

    // Says that this browser signed in with Windows before, so the next time nobody has to press the button.
    private const string Cookie = "wikinatin-windows";

    public static IServiceCollection AddWindowsLogin(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = new WindowsLoginSettings(configuration.GetValue<bool>("WindowsLogin"));
        if (settings.IsOn && !string.IsNullOrWhiteSpace(configuration["CompanyLogin:Authority"]))
        {
            throw new InvalidOperationException("Use WindowsLogin or CompanyLogin, not both.");
        }

        return services.AddSingleton(settings).AddSingleton<WindowsAccounts>();
    }

    // IIS says that a request comes from "COMPANY\ana" before the wiki looks at it. Without this, everyone with a Windows
    // account would count as signed in, also someone no Admin added. Only our own cookie signs in.
    public static IApplicationBuilder UseOnlyOwnSignIn(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        return next(context);
    });

    public static bool IsRemembered(HttpRequest request) => request.Cookies.ContainsKey(Cookie);

    public static void Remember(HttpResponse response) => response.Cookies.Append(Cookie, "1", new CookieOptions
    {
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromDays(365),
        SameSite = SameSiteMode.Lax,
    });

    public static void Forget(HttpResponse response) => response.Cookies.Delete(Cookie);
}

// Id (a SID) never changes and is never given to someone else, but a name can be. Name is such as "COMPANY\ana".
public record WindowsAccount(string Id, string Name);

// Asks Windows, which asks the Active Directory. Virtual because tests don't run on Windows.
public class WindowsAccounts(ILogger<WindowsAccounts> logger)
{
    // Null when Windows doesn't know the name.
    public virtual WindowsAccount? Find(string name)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var id = (SecurityIdentifier)new NTAccount(name).Translate(typeof(SecurityIdentifier));

            // Not a name such as "Everyone".
            return id.IsAccountSid() ? new WindowsAccount(id.Value, id.Translate(typeof(NTAccount)).Value) : null;
        }
        catch (SystemException error)
        {
            logger.LogWarning("Windows can't find an account: {Reason}.", error.GetType().Name);
            return null;
        }
    }
}
