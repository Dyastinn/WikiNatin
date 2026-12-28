using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public record CreateFirstAdminCommand(string Name, string Email, string Password);

public enum CreateFirstAdminResult
{
    Created,
    AlreadySetUp,
    PasswordTooCommon,
}

public class CreateFirstAdminHandler(
    WikiDbContext db,
    UserManager<User> users,
    RoleManager<Role> roles,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<CreateFirstAdminHandler> logger)
{
    public async Task<CreateFirstAdminResult> HandleAsync(CreateFirstAdminCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // When two people send the form at the same moment, the second one waits here, and then finds a user.
        await db.Database.ExecuteSqlAsync($"LOCK TABLE users IN EXCLUSIVE MODE", cancellationToken);
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return CreateFirstAdminResult.AlreadySetUp;
        }

        if (!await roles.RoleExistsAsync(Role.Admin))
        {
            Check(await roles.CreateAsync(new Role { Name = Role.Admin }));
        }

        var email = command.Email.Trim();
        var user = new User { Name = command.Name.Trim(), Email = email, UserName = email };
        var created = await users.CreateAsync(user, command.Password);
        if (created.Errors.Any(error => error.Code == CommonPasswordCheck.ErrorCode))
        {
            return CreateFirstAdminResult.PasswordTooCommon;
        }

        Check(created);
        Check(await users.AddToRoleAsync(user, Role.Admin));
        await recordAudit.HandleAsync(
            new RecordAuditCommand(user.Id, AuditAction.UserCreated, user.Name, text["Audit.RoleAdded", Role.Admin]), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("The first Admin account was created: user {UserId}.", user.Id);
        return CreateFirstAdminResult.Created;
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
