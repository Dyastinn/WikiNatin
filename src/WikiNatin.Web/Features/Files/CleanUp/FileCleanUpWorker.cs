using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

// Deletes unused files once a day. More copies of the app can do this at the same time.
public class FileCleanUpWorker(
    IServiceScopeFactory scopes, MigrationState migrations, ILogger<FileCleanUpWorker> logger) : BackgroundService
{
    // Long enough for someone to come back to a text that was open all week.
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(7);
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
            await CleanUpAsync(stoppingToken);
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task CleanUpAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var count = await scope.ServiceProvider.GetRequiredService<DeleteUnusedFilesHandler>()
                .HandleAsync(new DeleteUnusedFilesCommand(DateTimeOffset.UtcNow - KeepFor), stoppingToken);
            logger.LogInformation("Deleted {Count} uploaded files that were never saved in a page.", count);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Such as a database that is away. An error here would otherwise stop the whole app.
            logger.LogError(error, "Could not delete unused files. Trying again in {Interval}.", Interval);
        }
    }
}
