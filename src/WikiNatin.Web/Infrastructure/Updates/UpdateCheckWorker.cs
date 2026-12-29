namespace WikiNatin.Web.Infrastructure;

// Looks for a new version once a day.
public class UpdateCheckWorker(IServiceScopeFactory scopes, MigrationState migrations, ILogger<UpdateCheckWorker> logger)
    : DailyWorker(scopes, migrations, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken stoppingToken) =>
        services.GetRequiredService<UpdateCheck>().CheckAsync(AppVersion.Number, stoppingToken);
}
