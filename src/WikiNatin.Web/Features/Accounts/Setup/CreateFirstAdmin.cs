using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Accounts;

public record CreateFirstAdminCommand(string Name, string Email, string Password);

public class CreateFirstAdminHandler(
    WikiDbContext db, UserManager<User> users, RoleManager<Role> roles, ILogger<CreateFirstAdminHandler> logger)
{
    // False when there already is a user. Then nothing changes.
    public async Task<bool> HandleAsync(CreateFirstAdminCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // When two people send the form at the same moment, the second one waits here, and then finds a user.
        await db.Database.ExecuteSqlAsync($"LOCK TABLE users IN EXCLUSIVE MODE", cancellationToken);
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return false;
        }

        if (!await roles.RoleExistsAsync(Role.Admin))
        {
            Check(await roles.CreateAsync(new Role { Name = Role.Admin }));
        }

        var email = command.Email.Trim();
        var user = new User { Name = command.Name.Trim(), Email = email, UserName = email };
        Check(await users.CreateAsync(user, command.Password));
        Check(await users.AddToRoleAsync(user, Role.Admin));
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("The first Admin account was created: user {UserId}.", user.Id);
        return true;
    }

    // The form has the same rules, so this only fails when the two don't match. The codes have no personal data.
    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Code)));
        }
    }
}
