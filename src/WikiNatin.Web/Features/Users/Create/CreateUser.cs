using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public record CreateUserCommand(string Name, string Email, IReadOnlyCollection<long>? RoleIds = null);

// The password is only known here. The database has its hash.
public record CreatedUser(long Id, string TemporaryPassword);

public class CreateUserHandler(
    WikiDbContext db, UserManager<User> users, SetUserRolesHandler setUserRoles, ILogger<CreateUserHandler> logger)
{
    // Null when another user has this email.
    public async Task<CreatedUser?> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();
        var user = new User { Name = command.Name.Trim(), Email = email, UserName = email, MustChangePassword = true };
        var password = TemporaryPassword.Create();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await IdentitySaver.SaveAsync(
            () => users.CreateAsync(user, password), nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return null;
        }

        // Never refused for a new user, because the Admin who creates them stays Admin.
        await setUserRoles.HandleAsync(new SetUserRolesCommand(user.Id, command.RoleIds ?? []), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("User {UserId} was created.", user.Id);
        return new CreatedUser(user.Id, password);
    }
}
