using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.RecycleBin;

// Once a day, so something can stay up to a day longer than the bin says. More copies of the app can do this at the same time.
public class RecycleBinWorker(
    IServiceScopeFactory scopes, MigrationState migrations, ILogger<RecycleBinWorker> logger) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        do
        {
            await Task.Delay(FirstDelay, stoppingToken);
        }
        while (!migrations.IsDone);

        while (true)
        {
            await DeleteAsync(stoppingToken);
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task DeleteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DeleteExpiredHandler>()
                .HandleAsync(new DeleteExpiredCommand(), stoppingToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Such as a database that is away. An error here would otherwise stop the whole app.
            logger.LogError(error, "Could not empty the recycle bin. Trying again in {Interval}.", Interval);
        }
    }
}
