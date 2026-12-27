using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// UserId and Code are from the link in the email.
public record SetForgottenPasswordCommand(long UserId, string Code, string NewPassword);

public enum SetForgottenPasswordResult
{
    Changed,
    LinkExpired,
    TooCommon,
}

public class SetForgottenPasswordHandler(
    WikiDbContext db,
    UserManager<User> users,
    ResetLinks links,
    RecordAuditHandler recordAudit,
    ILogger<SetForgottenPasswordHandler> logger)
{
    // Signs nobody in: that goes through the sign-in page, like always.
    public async Task<SetForgottenPasswordResult> HandleAsync(SetForgottenPasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await links.FindUserAsync(command.UserId, command.Code);
        if (user is null)
        {
            return SetForgottenPasswordResult.LinkExpired;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        user.MustChangePassword = false;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var result = await users.RemovePasswordAsync(user); // Also ends every session of the user, and every other link.
        if (result.Succeeded)
        {
            result = await users.AddPasswordAsync(user, command.NewPassword);
        }

        if (!result.Succeeded)
        {
            var codes = result.Errors.Select(error => error.Code).ToList();
            if (codes.Contains(CommonPasswordCheck.ErrorCode))
            {
                return SetForgottenPasswordResult.TooCommon;
            }

            // The link was used twice at the same moment, and the other one was first.
            if (codes.Contains(nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            {
                return SetForgottenPasswordResult.LinkExpired;
            }

            throw new InvalidOperationException(string.Join(", ", codes));
        }

        await recordAudit.HandleAsync(new RecordAuditCommand(user.Id, AuditAction.PasswordReset, user.Name), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} chose a new password with a link from an email.", user.Id);
        return SetForgottenPasswordResult.Changed;
    }
}
