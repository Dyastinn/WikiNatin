using System.Threading.Channels;

namespace WikiNatin.Web.Features.Accounts;

// The emails people typed, until ResetLinkWorker gets to them. Only in memory: after a restart, people ask again.
public class ResetLinkQueue(ILogger<ResetLinkQueue> logger)
{
    // More than this at once is not people. The rest is dropped, so the memory can't fill up.
    private const int MaxWaiting = 100;

    private readonly Channel<string> emails = Channel.CreateBounded<string>(MaxWaiting);

    public void Add(string email)
    {
        if (!emails.Writer.TryWrite(email))
        {
            logger.LogWarning("Too many people ask for a new password at once. One was left out.");
        }
    }

    public IAsyncEnumerable<string> ReadAllAsync(CancellationToken cancellationToken) => emails.Reader.ReadAllAsync(cancellationToken);
}
