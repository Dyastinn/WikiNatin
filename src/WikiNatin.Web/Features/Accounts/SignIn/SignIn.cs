using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Accounts;

public record SignInCommand(string Email, string Password, bool IsRemembered);

public class SignInHandler(
    UserManager<User> users, SignInManager<User> signInManager, ILogger<SignInHandler> logger)
{
    // False for every reason, so nobody can find out here which emails have an account.
    public async Task<bool> HandleAsync(SignInCommand command)
    {
        var user = await users.FindByEmailAsync(command.Email.Trim());
        if (user is null || user.DisabledAt is not null || await users.IsLockedOutAsync(user))
        {
            // Takes as long as checking a real password. Otherwise a quick answer would say that much.
            users.PasswordHasher.HashPassword(new User { Name = "" }, command.Password);
            logger.LogWarning("Sign-in refused: {Reason}.", user is null ? "unknown email" : $"user {user.Id} is locked or disabled");
            return false;
        }

        // Counts wrong passwords, and locks the account after five (IdentityServices).
        var result = await signInManager.PasswordSignInAsync(
            user, command.Password, command.IsRemembered, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            logger.LogWarning("Sign-in refused: wrong password for user {UserId}.", user.Id);
            return false;
        }

        logger.LogInformation("User {UserId} signed in.", user.Id);
        return true;
    }
}
