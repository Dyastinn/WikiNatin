using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public record ChangePasswordCommand(long UserId, string CurrentPassword, string NewPassword);

public enum ChangePasswordResult
{
    Changed,
    WrongPassword,
    SamePassword,
    TooCommon,
}

public class ChangePasswordHandler(
    UserManager<User> users, SignInManager<User> signInManager, ILogger<ChangePasswordHandler> logger)
{
    public async Task<ChangePasswordResult> HandleAsync(ChangePasswordCommand command)
    {
        var user = await users.FindByIdAsync(command.UserId.ToString(CultureInfo.InvariantCulture))
            ?? throw new InvalidOperationException("The signed-in user is gone.");

        // Wrong tries count here too. Otherwise someone at an open computer could guess without end.
        var check = await signInManager.CheckPasswordSignInAsync(user, command.CurrentPassword, lockoutOnFailure: true);
        if (!check.Succeeded)
        {
            logger.LogWarning("Password not changed: wrong current password for user {UserId}.", user.Id);
            return ChangePasswordResult.WrongPassword;
        }

        if (command.NewPassword == command.CurrentPassword)
        {
            return ChangePasswordResult.SamePassword;
        }

        user.MustChangePassword = false;
        var result = await users.ChangePasswordAsync(user, command.CurrentPassword, command.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code == CommonPasswordCheck.ErrorCode)
                ? ChangePasswordResult.TooCommon
                : throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Code)));
        }

        // A new password signs out everywhere. This keeps the browser that changed it signed in.
        await signInManager.RefreshSignInAsync(user);
        logger.LogInformation("User {UserId} changed their password.", user.Id);
        return ChangePasswordResult.Changed;
    }
}
