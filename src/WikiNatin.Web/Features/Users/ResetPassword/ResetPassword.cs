using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Users;

// ActorId is who does it.
public record ResetPasswordCommand(long Id, long ActorId);

// From the command on the server. Whoever can run that can also read the database, so nobody is checked.
public record ResetPasswordOnServerCommand(string Email);

// Without a password, there is no such user, or only Admin can change them.
public record ResetPasswordResult(NewPassword? Password, bool IsRefused = false);

public class ResetPasswordHandler(
    WikiDbContext db, UserManager<User> users, RecordAuditHandler recordAudit, ILogger<ResetPasswordHandler> logger)
{
    public async Task<ResetPasswordResult> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAdminsAsync(cancellationToken);
        var user = await users.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            return new ResetPasswordResult(null);
        }

        if (!await db.CanChangeUserAsync(command.ActorId, user.Id, cancellationToken))
        {
            return new ResetPasswordResult(null, IsRefused: true);
        }

        var password = await ResetAsync(user);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.ActorId, AuditAction.PasswordReset, user.Name), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("The password of user {UserId} was reset by user {ActorId}.", user.Id, command.ActorId);
        return new ResetPasswordResult(password);
    }

    // Null when there is no such user.
    public async Task<NewPassword?> HandleAsync(ResetPasswordOnServerCommand command, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(command.Email);
        if (user is null)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var password = await ResetAsync(user);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(null, AuditAction.PasswordReset, user.Name), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("The password of user {UserId} was reset on the server.", user.Id);
        return password;
    }

    private async Task<NewPassword> ResetAsync(User user)
    {
        var password = TemporaryPassword.Create();
        user.MustChangePassword = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        Check(await users.RemovePasswordAsync(user)); // Also ends every session of the user.
        Check(await users.AddPasswordAsync(user, password));
        return new NewPassword(user.Name, user.Email!, password);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Code)));
        }
    }
}
