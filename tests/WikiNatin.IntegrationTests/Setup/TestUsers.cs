using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests;

public static class TestUsers
{
    // Creates a user and returns the cookie they would get from signing in. They have no password, because
    // hashing one takes long, and most tests don't need it. The app checks the cookie as usual.
    // With a level, canCreateSpaces or canManageUsers, they also get a role of their own.
    public static async Task<string> CreateUserAsync(
        this TestApp app, string name, bool isAdmin = false,
        AccessLevel allSpaces = AccessLevel.None, bool canCreateSpaces = false, bool canManageUsers = false)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var email = $"{Guid.NewGuid():N}@example.com";
        var user = new User { Name = name, Email = email, UserName = email };
        Assert.True((await users.CreateAsync(user)).Succeeded);
        if (isAdmin)
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<Role>>();
            if (!await roles.RoleExistsAsync(Role.Admin))
            {
                await roles.CreateAsync(new Role { Name = Role.Admin });
            }

            await users.AddToRoleAsync(user, Role.Admin);
        }

        if (allSpaces != AccessLevel.None || canCreateSpaces || canManageUsers)
        {
            var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
            var role = new Role
            {
                Name = $"Role of {name}",
                AllSpacesLevel = allSpaces,
                CanCreateSpaces = canCreateSpaces,
                CanManageUsers = canManageUsers,
            };
            db.Roles.Add(role);
            await db.SaveChangesAsync();
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = role.Id });
            await db.SaveChangesAsync();
        }

        const string scheme = "Identity.Application"; // IdentityConstants.ApplicationScheme
        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<User>>().CreateAsync(user);
        var cookie = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        var now = DateTimeOffset.UtcNow;
        var ticket = new AuthenticationTicket(
            principal, new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = now.AddDays(1) }, scheme);
        return $"{cookie.Cookie.Name}={cookie.TicketDataFormat.Protect(ticket)}";
    }
}
