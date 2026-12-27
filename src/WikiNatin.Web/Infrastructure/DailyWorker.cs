namespace WikiNatin.Web.Infrastructure;

// Work that the app does by itself once a day, and a minute after it starts.
public abstract class DailyWorker(IServiceScopeFactory scopes, MigrationState migrations, ILogger logger) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    // For example: call a handler from these services.
    protected abstract Task WorkAsync(IServiceProvider services, CancellationToken stoppingToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        do
        {
            await Task.Delay(FirstDelay, stoppingToken);
        }
        while (!migrations.IsDone);

        while (true)
        {
            await TryWorkAsync(stoppingToken);
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task TryWorkAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await WorkAsync(scope.ServiceProvider, stoppingToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Such as a database that is away. An error here would otherwise stop the whole app.
            logger.LogError(error, "{Worker} failed. Trying again in {Interval}.", GetType().Name, Interval);
        }
    }
}
