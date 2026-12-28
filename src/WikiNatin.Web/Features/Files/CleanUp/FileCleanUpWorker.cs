using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

// Deletes unused files once a day.
public class FileCleanUpWorker(IServiceScopeFactory scopes, MigrationState migrations, ILogger<FileCleanUpWorker> logger)
    : DailyWorker(scopes, migrations, logger)
{
    // Long enough for someone to come back to a text that was open all week.
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(7);

    protected override Task WorkAsync(IServiceProvider services, CancellationToken stoppingToken) =>
        services.GetRequiredService<DeleteUnusedFilesHandler>()
            .HandleAsync(new DeleteUnusedFilesCommand(DateTimeOffset.UtcNow - KeepFor), stoppingToken);
}
