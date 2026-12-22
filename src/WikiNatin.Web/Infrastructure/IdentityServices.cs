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
            })
            .AddRoles<Role>()
            .AddEntityFrameworkStores<WikiDbContext>();

        // What OWASP advises for PBKDF2 with SHA-512, which Identity uses. Its default is 100,000.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        return services;
    }
}
