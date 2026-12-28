using MailKit.Net.Smtp;

namespace WikiNatin.Web.Features.Accounts;

// Sends the links in the background. The page would otherwise be slower for an email that has an account.
public class ResetLinkWorker(ResetLinkQueue queue, IServiceScopeFactory scopes, ILogger<ResetLinkWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SendResetLinkHandler>()
                    .HandleAsync(new SendResetLinkCommand(email), stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                // Without its message, because mail servers put the address of the person in it.
                logger.LogError(
                    "Could not send a link for a new password: {Error} {Code}. The command test-email says more (docs/install.md).",
                    error.GetType().Name, (error as SmtpCommandException)?.StatusCode);
            }
        }
    }
}
