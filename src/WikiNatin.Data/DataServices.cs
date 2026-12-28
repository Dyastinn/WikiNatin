using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace WikiNatin.Data;

public static class DataServices
{
    public static IServiceCollection AddWikiData(this IServiceCollection services)
    {
        services.AddDbContext<WikiDbContext>((provider, options) => options
            .UseNpgsql(TurnOffJit(provider.GetRequiredService<IConfiguration>().GetConnectionString("Database")))
            .UseSnakeCaseNamingConvention());

        return services;
    }

    // Postgres would otherwise compile the queries that check access, which takes half a second to save
    // a few milliseconds.
    public static string TurnOffJit(string? connectionString)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        settings.Options = $"{settings.Options} -c jit=off".Trim();
        return settings.ConnectionString;
    }
}
