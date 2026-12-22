using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public record EditUserCommand(long Id, string Name, string Email, IReadOnlyCollection<long> RoleIds);

public enum EditUserResult
{
    Saved,
    NotFound,
    EmailTaken,

    // Without the Admin role on this user, nobody could manage the wiki.
    LastAdmin,
}

public class EditUserHandler(
    WikiDbContext db, UserManager<User> users, SetUserRolesHandler setUserRoles, ILogger<EditUserHandler> logger)
{
    public async Task<EditUserResult> HandleAsync(EditUserCommand command, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            return EditUserResult.NotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        user.Name = command.Name.Trim();
        user.Email = user.UserName = command.Email.Trim();
        if (!await IdentitySaver.SaveAsync(
            () => users.UpdateAsync(user), nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return EditUserResult.EmailTaken;
        }

        if (!await setUserRoles.HandleAsync(new SetUserRolesCommand(user.Id, command.RoleIds), cancellationToken))
        {
            return EditUserResult.LastAdmin;
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} was changed.", user.Id);
        return EditUserResult.Saved;
    }
}
