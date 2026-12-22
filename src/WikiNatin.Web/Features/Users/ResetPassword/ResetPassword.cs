using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Users;

// Finds the user by id, or by email from the command on the server.
public record ResetPasswordCommand(long? Id = null, string? Email = null);

public class ResetPasswordHandler(
    WikiDbContext db, UserManager<User> users, ILogger<ResetPasswordHandler> logger)
{
    // Null when there is no such user.
    public async Task<NewPassword?> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var user = command.Id is { } id
            ? await users.FindByIdAsync(id.ToString(CultureInfo.InvariantCulture))
            : await users.FindByEmailAsync(command.Email!);
        if (user is null)
        {
            return null;
        }

        var password = TemporaryPassword.Create();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        user.MustChangePassword = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        Check(await users.RemovePasswordAsync(user)); // Also ends every session of the user.
        Check(await users.AddPasswordAsync(user, password));
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("The password of user {UserId} was reset.", user.Id);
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
