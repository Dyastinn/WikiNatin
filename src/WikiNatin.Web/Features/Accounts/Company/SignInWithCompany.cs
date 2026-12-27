using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public record SignInWithCompanyCommand(CompanyAccount Account);

public class SignInWithCompanyHandler(
    WikiDbContext db,
    UserManager<User> users,
    SignInManager<User> signInManager,
    IOptions<CompanyLoginSettings> settings,
    RecordAuditHandler recordAudit,
    ILogger<SignInWithCompanyHandler> logger)
{
    // After this, the company is asked again. It says no to someone who left.
    private static readonly TimeSpan Time = TimeSpan.FromHours(12);

    // False when this account can't open the wiki: an Admin has to add the person first, with the same email.
    public async Task<bool> HandleAsync(SignInWithCompanyCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await users.FindByLoginAsync(settings.Value.Authority!, command.Account.Id)
            ?? await ConnectAsync(command.Account, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            logger.LogWarning("Company sign-in refused: {Reason}.", user is null ? "no user for it" : $"user {user.Id} is disabled");
            return false;
        }

        await RemovePasswordAsync(user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await signInManager.SignInAsync(user, new AuthenticationProperties
        {
            IsPersistent = false,
            ExpiresUtc = DateTimeOffset.UtcNow + Time,
            AllowRefresh = false,
        });
        logger.LogInformation("User {UserId} signed in with the company account.", user.Id);
        return true;
    }

    // The first time, the email says who it is. From then on only the id counts, so a new colleague who gets the email of
    // someone who left doesn't get their account too. Null when there is no such user, or they have another company account.
    private async Task<User?> ConnectAsync(CompanyAccount account, CancellationToken cancellationToken)
    {
        var authority = settings.Value.Authority!;
        var user = await users.FindByEmailAsync(account.Email);
        if (user is null || user.DisabledAt is not null
            || (await users.GetLoginsAsync(user)).Any(login => login.LoginProvider == authority))
        {
            return null;
        }

        if (!await IdentitySaver.SaveAsync(
            () => users.AddLoginAsync(user, new UserLoginInfo(authority, account.Id, null)),
            nameof(IdentityErrorDescriber.LoginAlreadyAssociated)))
        {
            return null; // Twice at the same moment. The other one connected it.
        }

        await recordAudit.HandleAsync(
            new RecordAuditCommand(user.Id, AuditAction.CompanyLoginConnected, user.Name), cancellationToken);
        logger.LogInformation("User {UserId} was connected to a company account.", user.Id);
        return user;
    }

    // Otherwise someone who left could still come in with it. Admin keeps theirs, for when the company login doesn't work,
    // but never a temporary one.
    private async Task RemovePasswordAsync(User user, CancellationToken cancellationToken)
    {
        if (user.PasswordHash is null
            || (!user.MustChangePassword && await db.IsAdminAsync(user.Id, cancellationToken)))
        {
            return;
        }

        user.MustChangePassword = false;
        var result = await users.RemovePasswordAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Code)));
        }
    }
}
