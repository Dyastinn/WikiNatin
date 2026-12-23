using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Users;

// Also turns a user on again. ActorId is who does it.
public record DisableUserCommand(long Id, bool IsDisabled, long ActorId);

public enum DisableUserResult
{
    Saved,
    NotFound,

    // Yourself, or the last Admin. Nobody could manage the wiki any more.
    NotAllowed,

    // Only Admin can change this user.
    Refused,
}

public class DisableUserHandler(
    WikiDbContext db, UserManager<User> users, RecordAuditHandler recordAudit, ILogger<DisableUserHandler> logger)
{
    public async Task<DisableUserResult> HandleAsync(DisableUserCommand command, CancellationToken cancellationToken)
    {
        if (command.IsDisabled && command.Id == command.ActorId)
        {
            return DisableUserResult.NotAllowed;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAdminsAsync(cancellationToken);
        var user = await users.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            return DisableUserResult.NotFound;
        }

        if (!await db.CanChangeUserAsync(command.ActorId, user.Id, cancellationToken))
        {
            return DisableUserResult.Refused;
        }

        if (command.IsDisabled && !await db.HasOtherAdminAsync(user.Id, cancellationToken))
        {
            return DisableUserResult.NotAllowed;
        }

        user.DisabledAt = command.IsDisabled ? DateTimeOffset.UtcNow : null;
        await users.UpdateSecurityStampAsync(user); // Saves, and ends every session of the user.
        await recordAudit.HandleAsync(
            new RecordAuditCommand(
                command.ActorId, command.IsDisabled ? AuditAction.UserDisabled : AuditAction.UserEnabled, user.Name),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "User {UserId} was {Change} by user {ActorId}.", user.Id, command.IsDisabled ? "disabled" : "enabled", command.ActorId);
        return DisableUserResult.Saved;
    }
}
