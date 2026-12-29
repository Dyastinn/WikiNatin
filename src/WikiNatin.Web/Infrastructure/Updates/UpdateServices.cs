namespace WikiNatin.Web.Infrastructure;

public static class UpdateServices
{
    private const int MaxAnswerBytes = 1024 * 1024;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // CheckForUpdates=false turns it off. Then the wiki never contacts GitHub.
    public static IServiceCollection AddUpdateCheck(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<NewVersion>();
        if (!configuration.GetValue("CheckForUpdates", defaultValue: true))
        {
            return services;
        }

        services.AddHttpClient<UpdateCheck>(http =>
        {
            http.Timeout = Limit;
            http.MaxResponseContentBufferSize = MaxAnswerBytes;
            // GitHub refuses requests without a name.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("WikiNatin");
        });
        return services.AddHostedService<UpdateCheckWorker>();
    }
}
