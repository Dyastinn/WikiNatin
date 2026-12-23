namespace WikiNatin.Web.Features.Export;

public static class ExportServices
{
    public static IServiceCollection AddExport(this IServiceCollection services) => services
        .AddScoped<MakeExportHandler>();
}
