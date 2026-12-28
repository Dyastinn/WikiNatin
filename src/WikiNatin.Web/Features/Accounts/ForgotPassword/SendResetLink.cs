using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public record SendResetLinkCommand(string Email);

public class SendResetLinkHandler(
    UserManager<User> users,
    ResetLinks links,
    ResetLinkLimit limit,
    MailSender mail,
    IOptions<CompanyLoginSettings> companyLogin,
    WindowsLoginSettings windowsLogin,
    IStringLocalizer text,
    ILogger<SendResetLinkHandler> logger)
{
    public async Task HandleAsync(SendResetLinkCommand command, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(command.Email.Trim());
        if (user is null || user.DisabledAt is not null)
        {
            logger.LogInformation(
                "No link for a new password was sent: {Reason}.", user is null ? "unknown email" : $"user {user.Id} is disabled");
            return;
        }

        // They sign in with their account at work. A password would still work after they leave the company.
        if (user.PasswordHash is null && (companyLogin.Value.IsOn || windowsLogin.IsOn))
        {
            logger.LogInformation("No link for a new password was sent: user {UserId} has only an account at work.", user.Id);
            return;
        }

        if (!limit.TryUse(user.Id))
        {
            logger.LogWarning("User {UserId} got no link for a new password, because they had several in the last hour.", user.Id);
            return;
        }

        // To the address in the database, not the one that was typed.
        await mail.SendAsync(
            user.Email!,
            text["Accounts.ResetMailSubject"],
            text["Accounts.ResetMailText", user.Name, await links.CreateAsync(user)],
            cancellationToken);
        logger.LogInformation("User {UserId} got a link for a new password.", user.Id);
    }
}
