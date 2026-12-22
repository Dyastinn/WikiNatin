using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.Data;

public static class DataServices
{
    public static IServiceCollection AddWikiData(this IServiceCollection services)
    {
        services.AddDbContext<WikiDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString("Database"))
            .UseSnakeCaseNamingConvention());

        return services;
    }
}
