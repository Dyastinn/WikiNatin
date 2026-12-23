using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public record CreateUserCommand(string Name, string Email, IReadOnlyCollection<long> RoleIds, long ActorId);

// The password is only known here. The database has its hash.
public record CreatedUser(long Id, string TemporaryPassword);

// Without a user, the email is taken, or only Admin can give one of the roles.
public record CreateUserResult(CreatedUser? User, bool IsRefused = false);

public class CreateUserHandler(
    WikiDbContext db,
    UserManager<User> users,
    SetUserRolesHandler setUserRoles,
    RecordAuditHandler recordAudit,
    ILogger<CreateUserHandler> logger)
{
    public async Task<CreateUserResult> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();
        var user = new User { Name = command.Name.Trim(), Email = email, UserName = email, MustChangePassword = true };
        var password = TemporaryPassword.Create();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await IdentitySaver.SaveAsync(
            () => users.CreateAsync(user, password), nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return new CreateUserResult(null);
        }

        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.ActorId, AuditAction.UserCreated, user.Name), cancellationToken);
        var setRoles = new SetUserRolesCommand(user.Id, command.RoleIds, command.ActorId);
        if (await setUserRoles.HandleAsync(setRoles, cancellationToken) == SetUserRolesResult.Refused)
        {
            return new CreateUserResult(null, IsRefused: true);
        }

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("User {UserId} was created by user {ActorId}.", user.Id, command.ActorId);
        return new CreateUserResult(new CreatedUser(user.Id, password));
    }
}
