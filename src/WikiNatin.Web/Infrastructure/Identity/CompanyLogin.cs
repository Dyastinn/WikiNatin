using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace WikiNatin.Web.Infrastructure;

// The "CompanyLogin" part of the configuration (OIDC_ in .env): signing in with the account people have at their company,
// at Microsoft, Google or another service that knows OpenID Connect. Without an authority, there are only passwords.
public class CompanyLoginSettings
{
    // On the button: "Sign in with Microsoft".
    public string Name { get; set; } = "your company account";

    // The address of the service, such as https://login.microsoftonline.com/<tenant id>/v2.0
    public string? Authority { get; set; }

    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public bool IsOn => !string.IsNullOrWhiteSpace(Authority);
}

public static class CompanyLogin
{
    public const string Scheme = "CompanyLogin";

    // Where the service sends people back to. It has to know this address (docs/company-login.md).
    public const string CallbackPath = "/signin-oidc";

    // The page that starts it, and that finishes it or says what is wrong.
    public const string PagePath = "/signin/company";

    public static IServiceCollection AddCompanyLogin(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<CompanyLoginSettings>, CompanyLoginCheck>();
        services.AddOptions<CompanyLoginSettings>().BindConfiguration("CompanyLogin").ValidateOnStart();

        var settings = configuration.GetSection("CompanyLogin").Get<CompanyLoginSettings>();
        if (settings is { IsOn: true })
        {
            services.AddAuthentication().AddOpenIdConnect(Scheme, options => Configure(options, settings));
        }

        return services;
    }

    // ASP.NET Core does the protocol: it checks who signed the answer, for whom it is, and that it belongs to this browser.
    private static void Configure(OpenIdConnectOptions options, CompanyLoginSettings settings)
    {
        options.Authority = settings.Authority;
        options.ClientId = settings.ClientId;
        options.ClientSecret = settings.ClientSecret;
        options.CallbackPath = CallbackPath;

        // The browser only brings a code, which the server changes for the answer. The code works once, and only with a
        // secret that this server made for it (PKCE).
        options.ResponseType = "code";
        options.ResponseMode = "query";
        options.UsePkce = true;

        // With "query" the browser comes back by a normal link, so these cookies don't have to be open to other sites.
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SameSite = SameSiteMode.Lax;

        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("email");
        options.Scope.Add("profile");

        // Keep the names that the service uses. Some only give the email when asked again.
        options.MapInboundClaims = false;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.ClaimActions.MapUniqueJsonKey("email_verified", "email_verified");
        options.ClaimActions.MapUniqueJsonKey("hd", "hd");

        // For five minutes, until the page knows which user of the wiki this is.
        options.SignInScheme = IdentityConstants.ExternalScheme;

        // Such as someone who presses Cancel, or a wrong secret.
        options.Events.OnRemoteFailure = context =>
        {
            context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CompanyLogin))
                .LogWarning(context.Failure, "Signing in with the company account failed.");
            context.Response.Redirect($"{PagePath}?handler=Failed");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }
}

// Stops the app when it starts, instead of when the first person signs in.
public class CompanyLoginCheck(IConfiguration configuration) : IValidateOptions<CompanyLoginSettings>
{
    // With these addresses of Microsoft, people of every company in the world could sign in.
    private static readonly string[] ForEveryone = ["common", "organizations", "consumers"];

    public ValidateOptionsResult Validate(string? name, CompanyLoginSettings settings)
    {
        if (!settings.IsOn)
        {
            return ValidateOptionsResult.Skip;
        }

        var errors = new List<string>();
        if (!Uri.TryCreate(settings.Authority, UriKind.Absolute, out var authority) || authority.Scheme != Uri.UriSchemeHttps)
        {
            errors.Add("OIDC_AUTHORITY must be an address with https://.");
        }
        else if (authority.Segments.Any(segment => ForEveryone.Contains(segment.Trim('/'), StringComparer.OrdinalIgnoreCase)))
        {
            errors.Add("OIDC_AUTHORITY must have the tenant id of your own company in it, not \"common\" or \"organizations\".");
        }

        if (string.IsNullOrWhiteSpace(settings.ClientId) || string.IsNullOrWhiteSpace(settings.ClientSecret))
        {
            errors.Add("OIDC_AUTHORITY also needs OIDC_CLIENT_ID and OIDC_CLIENT_SECRET.");
        }

        if (PublicAddress.Read(configuration) is null)
        {
            errors.Add("OIDC_AUTHORITY also needs PUBLIC_ADDRESS, because the service sends people back to it.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
