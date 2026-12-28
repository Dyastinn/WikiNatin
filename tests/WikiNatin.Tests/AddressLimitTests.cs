using System.Net;
using WikiNatin.Web.Features.Accounts;

namespace WikiNatin.Tests;

public class AddressLimitTests
{
    private readonly TestClock clock = new();
    private readonly AddressLimit limit;

    public AddressLimitTests() => limit = new AddressLimit(clock);

    [Fact]
    public void Address_can_try_again_after_five_minutes()
    {
        UseAll("203.0.113.1");

        Assert.False(TryUse("203.0.113.1"));
        clock.Now += TimeSpan.FromMinutes(4);
        Assert.False(TryUse("203.0.113.1"));
        clock.Now += TimeSpan.FromMinutes(1);
        Assert.True(TryUse("203.0.113.1"));
    }

    [Fact]
    public void Other_addresses_and_other_actions_count_on_their_own()
    {
        UseAll("203.0.113.1");

        Assert.True(TryUse("203.0.113.2"));
        Assert.True(limit.TryUse(LimitedAction.ForgotPassword, IPAddress.Parse("203.0.113.1")));
        Assert.True(limit.TryUse(LimitedAction.SignIn, null));
    }

    [Theory]
    [InlineData("203.0.113.1", "::ffff:203.0.113.1", false)] // The same one, written in another way.
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", false)] // One home.
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", true)]
    public void Addresses_of_one_visitor_count_together(string first, string second, bool isAllowed)
    {
        UseAll(first);

        Assert.Equal(isAllowed, TryUse(second));
    }

    [Fact]
    public void Given_back_doesnt_count()
    {
        UseAll("203.0.113.1");

        limit.GiveBack(LimitedAction.SignIn, IPAddress.Parse("203.0.113.1"));
        limit.GiveBack(LimitedAction.SignIn, IPAddress.Parse("203.0.113.9")); // Never tried.

        Assert.True(TryUse("203.0.113.1"));
        Assert.False(TryUse("203.0.113.1"));
    }

    private bool TryUse(string address) => limit.TryUse(LimitedAction.SignIn, IPAddress.Parse(address));

    private void UseAll(string address)
    {
        for (var attempt = 1; attempt <= AddressLimit.MaxTries; attempt++)
        {
            Assert.True(TryUse(address));
        }
    }

    private class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
