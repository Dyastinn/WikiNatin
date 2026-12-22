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
    public const string PictureId = "picture_id";
    public const string MustChangePassword = "must_change_password";
    public const string ManageUsers = "manage_users";
    public const string CreateSpaces = "create_spaces";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(User user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(DisplayName, user.Name));
        if (user.PictureId is { } pictureId)
        {
            identity.AddClaim(new Claim(PictureId, pictureId.ToString(CultureInfo.InvariantCulture)));
        }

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
