using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

public static class IdentityServices
{
    // The rule for the pages about users and roles.
    public const string ManageUsers = "ManageUsers";

    // The rule for settings of the whole wiki.
    public const string AdminOnly = "AdminOnly";

    public const string CreateSpaces = "CreateSpaces";

    // A long password is stronger than a short one with symbols, so length is the only rule.
    public const int PasswordMinLength = 12;

    // Hashing a very long text would keep the server busy.
    public const int PasswordMaxLength = 128;

    public static IServiceCollection AddWikiIdentity(this IServiceCollection services)
    {
        services
            .AddIdentityCore<User>(options =>
            {
                options.Password.RequiredLength = PasswordMinLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = ""; // Any. It is an email, and the form checks that.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<Role>()
            .AddEntityFrameworkStores<WikiDbContext>()
            .AddPasswordValidator<CommonPasswordCheck>()
            .AddSignInManager()
            .AddTokenProvider<DataProtectorTokenProvider<User>>(TokenOptions.DefaultProvider)
            .AddClaimsPrincipalFactory<UserClaimsFactory>();

        // What OWASP advises for PBKDF2 with SHA-512, which Identity uses. Its default is 100,000.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);

        // For the links to choose a new password (ResetLinks.cs).
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

        services.AddHttpContextAccessor();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(ConfigureCookie);

        // Every page needs a signed-in user, also a page that is added later. Only [AllowAnonymous] opens one.
        services.AddAuthorizationBuilder()
            .AddPolicy(ManageUsers, policy => policy.RequireAssertion(context => context.User.CanManageUsers()))
            .AddPolicy(AdminOnly, policy => policy.RequireAssertion(context => context.User.IsAdmin()))
            .AddPolicy(CreateSpaces, policy => policy.RequireAssertion(context => context.User.CanCreateSpaces()))
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // The keys that protect the sign-in cookie. In the database, so an update of the app or a second copy of
        // it doesn't sign everyone out.
        services.AddDataProtection().SetApplicationName("WikiNatin").PersistKeysToDbContext<WikiDbContext>();

        // It would read the keys while the app starts, before a new install has the table. Now the first request does.
        foreach (var reader in services.Where(IsKeyReader).ToList())
        {
            services.Remove(reader);
        }

        return services;
    }

    private static bool IsKeyReader(ServiceDescriptor service) =>
        service.ServiceType == typeof(IHostedService) && service.ImplementationType?.Name == "DataProtectionHostedService";

    private static Task AskToSignIn(RedirectContext<CookieAuthenticationOptions> context)
    {
        var request = context.Request;
        if (request.Headers.ContainsKey("HX-Request"))
        {
            // htmx would put the sign-in page inside this page. Reloading leads to sign-in, and back here.
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["HX-Refresh"] = "true";
        }
        else
        {
            // A form can't be sent again after signing in, so that goes to the home page.
            context.Response.Redirect(HttpMethods.IsGet(request.Method) ? context.RedirectUri : context.Options.LoginPath);
        }

        return Task.CompletedTask;
    }

    // Scripts can't read the cookie (HttpOnly) and other sites can't send it with a form (SameSite=Lax);
    // both are the defaults of Identity.
    private static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = "wikinatin-sign-in";
        options.LoginPath = "/signin";
        options.ReturnUrlParameter = "returnUrl";
        options.ExpireTimeSpan = TimeSpan.FromDays(14); // Starts again when someone comes back halfway.
        options.Events.OnValidatePrincipal = CookieCheck.ValidateAsync;
        options.Events.OnRedirectToLogin = AskToSignIn;
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    }
}
