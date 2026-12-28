namespace WikiNatin.Web.Features.Accounts;

// So nobody can fill the mailbox of someone else. Only in memory, so a restart starts again.
public class ResetLinkLimit
{
    private const int MaxInTime = 3;
    private static readonly TimeSpan Time = TimeSpan.FromHours(1);

    private readonly Lock padlock = new();
    private readonly Dictionary<long, List<DateTimeOffset>> sent = [];

    // False when this user got enough of them already.
    public bool TryUse(long userId)
    {
        lock (padlock)
        {
            var now = DateTimeOffset.UtcNow;
            var times = sent.GetValueOrDefault(userId) ?? [];
            times.RemoveAll(time => time < now - Time);
            if (times.Count >= MaxInTime)
            {
                return false;
            }

            times.Add(now);
            sent[userId] = times;
            return true;
        }
    }
}
