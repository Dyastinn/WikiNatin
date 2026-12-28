using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

// Applies pending migrations at startup (D10). Keeps trying while the database is
// unavailable, so the app still starts and can say what is wrong.
public class MigrationWorker(
    IServiceScopeFactory scopes, MigrationState state, ILogger<MigrationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();

                // Without this, the log of a new install starts with an error about a missing table.
                await db.GetService<IHistoryRepository>().CreateIfNotExistsAsync(stoppingToken);
                await db.Database.MigrateAsync(stoppingToken);
                state.MarkDone();
                logger.LogInformation("The database is up to date.");
                return;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "Could not update the database. Trying again in {Delay}.", RetryDelay);
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }
}
