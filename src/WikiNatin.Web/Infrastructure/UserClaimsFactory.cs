using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

// What pages know about the signed-in user without asking the database. Identity adds the id, email and roles.
public class UserClaimsFactory(
    UserManager<User> users, RoleManager<Role> roles, WikiDbContext db, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<User, Role>(users, roles, options)
{
    public const string DisplayName = "display_name";
    public const string MustChangePassword = "must_change_password";
    public const string ManageUsers = "manage_users";
    public const string CreateSpaces = "create_spaces";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(User user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(DisplayName, user.Name));
        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(MustChangePassword, "true"));
        }

        if (await db.ProtectedUserIds().ContainsAsync(user.Id))
        {
            identity.AddClaim(new Claim(ManageUsers, "true"));
        }

        if (await db.CanCreateSpacesAsync(user.Id, CancellationToken.None))
        {
            identity.AddClaim(new Claim(CreateSpaces, "true"));
        }

        return identity;
    }
}

public static class CurrentUser
{
    // Null when nobody is signed in.
    public static long? GetUserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), CultureInfo.InvariantCulture, out var id) ? id : null;

    public static bool MustChangePassword(this ClaimsPrincipal user) => user.HasClaim(UserClaimsFactory.MustChangePassword, "true");

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Role.Admin);

    // Admin, or in a role that can. Not every user and role: some only Admin can change (D16).
    public static bool CanManageUsers(this ClaimsPrincipal user) => user.HasClaim(UserClaimsFactory.ManageUsers, "true");

    // Admin, or in a role that can.
    public static bool CanCreateSpaces(this ClaimsPrincipal user) => user.HasClaim(UserClaimsFactory.CreateSpaces, "true");

    public static string? GetDisplayName(this ClaimsPrincipal user) => user.FindFirstValue(UserClaimsFactory.DisplayName);
}
