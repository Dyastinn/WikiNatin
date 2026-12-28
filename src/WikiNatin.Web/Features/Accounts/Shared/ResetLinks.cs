using System.Buffers.Text;
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// The links to choose a new password. The code in one is made and checked by Identity, and is not in the database. It
// stops working after an hour (IdentityServices.cs), and as soon as the password, the email or the account changes.
public class ResetLinks(UserManager<User> users, IConfiguration configuration)
{
    // Always to PUBLIC_ADDRESS, never to the address of the request. Someone could make that up, and get the code.
    public async Task<string> CreateAsync(User user)
    {
        var address = PublicAddress.Read(configuration) ?? throw new InvalidOperationException("PUBLIC_ADDRESS is not set.");
        var code = await users.GenerateUserTokenAsync(user, TokenOptions.DefaultProvider, GetPurpose(user));
        return new Uri(address, $"/reset-password?user={user.Id}&code={Base64Url.EncodeToString(Convert.FromBase64String(code))}").ToString();
    }

    // Who the link is for. Null when it doesn't work, for whatever reason.
    public async Task<User?> FindUserAsync(long userId, string? code)
    {
        if (string.IsNullOrEmpty(code) || !Base64Url.IsValid(code))
        {
            return null;
        }

        var user = await users.FindByIdAsync(userId.ToString(CultureInfo.InvariantCulture));
        return user is { DisabledAt: null } && await users.VerifyUserTokenAsync(
            user, TokenOptions.DefaultProvider, GetPurpose(user), Convert.ToBase64String(Base64Url.DecodeFromChars(code)))
            ? user
            : null;
    }

    // With the email in it, so a link in an old mailbox stops working when the email of the user changes.
    private static string GetPurpose(User user) => $"Reset password of {user.NormalizedEmail}";
}
