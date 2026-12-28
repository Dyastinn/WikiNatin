using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

// Gives a user this Windows account, such as "COMPANY\ana", or none when it is empty. Call this inside a transaction, after
// checking that the actor can change the user.
public record SetWindowsAccountCommand(User User, string? Name, long ActorId);

public enum SetWindowsAccountResult
{
    Saved,

    // Windows doesn't know this name.
    Unknown,

    // Another user has this account.
    Taken,
}

public class SetWindowsAccountHandler(
    UserManager<User> users,
    WindowsAccounts accounts,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SetWindowsAccountHandler> logger)
{
    public async Task<SetWindowsAccountResult> HandleAsync(SetWindowsAccountCommand command, CancellationToken cancellationToken)
    {
        var user = command.User;
        var name = command.Name?.Trim() ?? "";
        var before = (await users.GetLoginsAsync(user)).SingleOrDefault(login => login.LoginProvider == WindowsLogin.Provider);
        if (name == (before?.ProviderDisplayName ?? ""))
        {
            return SetWindowsAccountResult.Saved;
        }

        // The id counts from here on, so a new colleague who gets the name of someone who left isn't let in.
        var account = name == "" ? null : accounts.Find(name);
        if (name != "" && account is null)
        {
            return SetWindowsAccountResult.Unknown;
        }

        if (before is not null)
        {
            await users.RemoveLoginAsync(user, before.LoginProvider, before.ProviderKey); // Also ends every session of the user.
        }

        if (account is not null && !await IdentitySaver.SaveAsync(
            () => users.AddLoginAsync(user, new UserLoginInfo(WindowsLogin.Provider, account.Id, account.Name)),
            nameof(IdentityErrorDescriber.LoginAlreadyAssociated)))
        {
            return SetWindowsAccountResult.Taken;
        }

        var change = text["Audit.Change", text["Audit.WindowsAccount"], before?.ProviderDisplayName ?? "-", account?.Name ?? "-"];
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.ActorId, AuditAction.UserChanged, user.Name, change), cancellationToken);
        logger.LogInformation("The Windows account of user {UserId} was changed by user {ActorId}.", user.Id, command.ActorId);
        return SetWindowsAccountResult.Saved;
    }
}
