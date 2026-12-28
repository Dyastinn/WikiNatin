using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Accounts;

// Signs in someone whose account at work was just checked, with the company login or with Windows.
public record StartWorkSessionCommand(User User);

public class StartWorkSessionHandler(WikiDbContext db, UserManager<User> users, SignInManager<User> signInManager)
{
    // After this, the account at work is checked again. That fails for someone who left.
    private static readonly TimeSpan Time = TimeSpan.FromHours(12);

    public async Task HandleAsync(StartWorkSessionCommand command, CancellationToken cancellationToken)
    {
        await RemovePasswordAsync(command.User, cancellationToken);
        await signInManager.SignInAsync(command.User, new AuthenticationProperties
        {
            IsPersistent = false,
            ExpiresUtc = DateTimeOffset.UtcNow + Time,
            AllowRefresh = false,
        });
    }

    // Otherwise someone who left could still come in with it. Admin keeps theirs, for when the account at work doesn't
    // work, but never a temporary one.
    private async Task RemovePasswordAsync(User user, CancellationToken cancellationToken)
    {
        if (user.PasswordHash is null
            || (!user.MustChangePassword && await db.IsAdminAsync(user.Id, cancellationToken)))
        {
            return;
        }

        user.MustChangePassword = false;
        var result = await users.RemovePasswordAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Code)));
        }
    }
}
