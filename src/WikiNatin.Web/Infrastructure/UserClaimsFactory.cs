using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

// What pages know about the signed-in user without asking the database. Identity adds the id, email and roles.
public class UserClaimsFactory(
    UserManager<User> users, RoleManager<Role> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<User, Role>(users, roles, options)
{
    public const string DisplayName = "display_name";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(User user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(DisplayName, user.Name));
        return identity;
    }
}

public static class CurrentUser
{
    // Null when nobody is signed in.
    public static long? GetUserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), CultureInfo.InvariantCulture, out var id) ? id : null;

    public static string? GetDisplayName(this ClaimsPrincipal user) => user.FindFirstValue(UserClaimsFactory.DisplayName);
}
