namespace WikiNatin.Web.Features.RecycleBin;

public static class RecycleBinServices
{
    public static IServiceCollection AddRecycleBin(this IServiceCollection services) => services
        .AddScoped<ListDeletedHandler>()
        .AddScoped<RestoreHandler>();
}
