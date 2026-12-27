using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.RecycleBin;

// Empties the recycle bin once a day, so something can stay up to a day longer than the bin says.
public class RecycleBinWorker(IServiceScopeFactory scopes, MigrationState migrations, ILogger<RecycleBinWorker> logger)
    : DailyWorker(scopes, migrations, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken stoppingToken) =>
        services.GetRequiredService<DeleteExpiredHandler>().HandleAsync(new DeleteExpiredCommand(), stoppingToken);
}
