using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests;

public static class DatabaseLocks
{
    // Goes on as soon as Postgres says that something waits for a lock. Fails when the work ends without waiting.
    public static async Task AssertIsWaitingAsync(this TestApp app, Task work)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await db.Database
            .SqlQuery<bool>($"""
                SELECT EXISTS (
                    SELECT FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock') AS "Value"
                """)
            .SingleAsync(limit.Token))
        {
            Assert.False(work.IsCompleted, "It didn't wait.");
            await Task.Delay(10, limit.Token);
        }

        Assert.False(work.IsCompleted, "It didn't wait.");
    }
}
