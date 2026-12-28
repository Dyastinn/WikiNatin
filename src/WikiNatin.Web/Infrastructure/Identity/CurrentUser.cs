using System.Globalization;
using System.Security.Claims;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

public static class CurrentUser
{
    // Every page needs signing in, so there always is one. For the few that don't, use FindUserId.
    public static long GetUserId(this ClaimsPrincipal user) =>
        user.FindUserId() ?? throw new InvalidOperationException("Nobody is signed in.");

    // Null when nobody is signed in.
    public static long? FindUserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), CultureInfo.InvariantCulture, out var id) ? id : null;

    public static bool MustChangePassword(this ClaimsPrincipal user) => user.HasClaim(UserClaimsFactory.MustChangePassword, "true");

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Role.Admin);

    // Admin, or in a role that can. Not every user and role: some only Admin can change (D16).
    public static bool CanManageUsers(this ClaimsPrincipal user) => user.HasClaim(UserClaimsFactory.ManageUsers, "true");

    // Admin, or in a role that can.
    public static bool CanCreateSpaces(this ClaimsPrincipal user) => user.HasClaim(UserClaimsFactory.CreateSpaces, "true");

    // Null without a picture.
    public static long? GetPictureId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(UserClaimsFactory.PictureId), CultureInfo.InvariantCulture, out var id) ? id : null;

    public static string? GetDisplayName(this ClaimsPrincipal user) => user.FindFirstValue(UserClaimsFactory.DisplayName);
}
