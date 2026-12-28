using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

// ActorId is who does it.
public record DisconnectUserCommand(long Id, long ActorId);

public enum DisconnectUserResult
{
    Disconnected,
    NotFound,

    // Only Admin can change this user.
    Refused,
}

public class DisconnectUserHandler(
    WikiDbContext db, UserManager<User> users, RecordAuditHandler recordAudit, ILogger<DisconnectUserHandler> logger)
{
    // Forgets the company account. The next one with the same email is connected instead, such as after the company made
    // the account of this person again.
    public async Task<DisconnectUserResult> HandleAsync(DisconnectUserCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAdminsAsync(cancellationToken);
        var user = await users.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            return DisconnectUserResult.NotFound;
        }

        if (!await db.CanChangeUserAsync(command.ActorId, user.Id, cancellationToken))
        {
            return DisconnectUserResult.Refused;
        }

        // A Windows account is changed in the form of the user.
        if (await db.UserLogins
            .Where(login => login.UserId == user.Id && login.LoginProvider != WindowsLogin.Provider)
            .ExecuteDeleteAsync(cancellationToken) == 0)
        {
            return DisconnectUserResult.NotFound;
        }

        await users.UpdateSecurityStampAsync(user); // Ends every session of the user.
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.ActorId, AuditAction.CompanyLoginDisconnected, user.Name), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} was disconnected from a company account by user {ActorId}.", user.Id, command.ActorId);
        return DisconnectUserResult.Disconnected;
    }
}
