namespace WikiNatin.Web.Features.Audit;

public static class AuditServices
{
    public static IServiceCollection AddAudit(this IServiceCollection services) => services
        .AddScoped<RecordAuditHandler>()
        .AddScoped<ListAuditHandler>()
        .AddScoped<ExportAuditHandler>()
        .AddScoped<GetAuditSettingsHandler>()
        .AddScoped<SaveAuditSettingsHandler>();
}
