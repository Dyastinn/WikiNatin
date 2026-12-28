using System.Net;
using System.Net.Sockets;

namespace WikiNatin.Web.Features.Accounts;

public enum LimitedAction
{
    SignIn,
    ForgotPassword,
    ResetPassword,
}

// So one computer can't try passwords on many accounts, or keep the server busy with hashing them. An office can share
// one address, so signing in counts only wrong tries. Only in memory, so a restart starts again.
public class AddressLimit(TimeProvider clock)
{
    public const int MaxTries = 20;
    public const int Minutes = 5;

    private static readonly TimeSpan Time = TimeSpan.FromMinutes(Minutes);

    private readonly Lock padlock = new();
    private readonly Dictionary<(LimitedAction, string), List<DateTimeOffset>> tries = [];
    private DateTimeOffset cleanedAt;

    // False when this address had enough of them. Counts before the work is done, so many at once don't get past it.
    public bool TryUse(LimitedAction action, IPAddress? address)
    {
        lock (padlock)
        {
            var now = clock.GetUtcNow();
            ForgetOld(now);
            var key = (action, GetKey(address));
            var times = tries.GetValueOrDefault(key) ?? [];
            times.RemoveAll(time => time <= now - Time);
            if (times.Count >= MaxTries)
            {
                return false;
            }

            times.Add(now);
            tries[key] = times;
            return true;
        }
    }

    // Takes back the last one, because it was a right password.
    public void GiveBack(LimitedAction action, IPAddress? address)
    {
        lock (padlock)
        {
            if (tries.GetValueOrDefault((action, GetKey(address))) is { Count: > 0 } times)
            {
                times.RemoveAt(times.Count - 1);
            }
        }
    }

    // Otherwise every address that ever came stays in memory.
    private void ForgetOld(DateTimeOffset now)
    {
        if (now - cleanedAt < Time)
        {
            return;
        }

        cleanedAt = now;
        foreach (var key in tries.Where(item => item.Value.All(time => time <= now - Time)).Select(item => item.Key).ToList())
        {
            tries.Remove(key);
        }
    }

    // One home or office has a whole block of IPv6 addresses: everything with the same first half.
    private static string GetKey(IPAddress? address)
    {
        if (address is null)
        {
            return "";
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6 && !address.IsIPv4MappedToIPv6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.MapToIPv4().ToString();
    }
}
