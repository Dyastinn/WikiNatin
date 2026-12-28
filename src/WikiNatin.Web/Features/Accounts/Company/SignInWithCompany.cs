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
    StartWorkSessionHandler startSession,
    IOptions<CompanyLoginSettings> settings,
    RecordAuditHandler recordAudit,
    ILogger<SignInWithCompanyHandler> logger)
{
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

        await transaction.CommitAsync(cancellationToken);
        await startSession.HandleAsync(new StartWorkSessionCommand(user), cancellationToken);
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
}
