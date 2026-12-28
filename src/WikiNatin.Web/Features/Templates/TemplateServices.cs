namespace WikiNatin.Web.Features.Templates;

public static class TemplateServices
{
    public static IServiceCollection AddTemplates(this IServiceCollection services) => services
        .AddScoped<ListTemplatesHandler>()
        .AddScoped<GetTemplateHandler>()
        .AddScoped<SaveTemplateHandler>()
        .AddScoped<DeleteTemplateHandler>();
}
