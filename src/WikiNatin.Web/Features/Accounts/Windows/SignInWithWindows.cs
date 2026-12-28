using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// AccountId is the id that Windows gave the account (WindowsAccount.Id).
public record SignInWithWindowsCommand(string AccountId);

public class SignInWithWindowsHandler(
    UserManager<User> users, StartWorkSessionHandler startSession, ILogger<SignInWithWindowsHandler> logger)
{
    // False when an Admin didn't fill in this account at a user.
    public async Task<bool> HandleAsync(SignInWithWindowsCommand command, CancellationToken cancellationToken)
    {
        var user = await users.FindByLoginAsync(WindowsLogin.Provider, command.AccountId);
        if (user is null || user.DisabledAt is not null)
        {
            logger.LogWarning("Windows sign-in refused: {Reason}.", user is null ? "no user for it" : $"user {user.Id} is disabled");
            return false;
        }

        await startSession.HandleAsync(new StartWorkSessionCommand(user), cancellationToken);
        logger.LogInformation("User {UserId} signed in with a Windows account.", user.Id);
        return true;
    }
}
