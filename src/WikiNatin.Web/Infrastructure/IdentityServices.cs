using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

public static class IdentityServices
{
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
            .AddSignInManager()
            .AddClaimsPrincipalFactory<UserClaimsFactory>();

        // What OWASP advises for PBKDF2 with SHA-512, which Identity uses. Its default is 100,000.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);

        services.AddHttpContextAccessor();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(ConfigureCookie);

        // The keys that protect the sign-in cookie. In the database, so an update of the app or a second copy of
        // it doesn't sign everyone out.
        services.AddDataProtection().SetApplicationName("WikiNatin").PersistKeysToDbContext<WikiDbContext>();
        return services;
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
    }
}
