namespace WikiNatin.Web.Features.Pages;

public static class PageServices
{
    public static IServiceCollection AddPages(this IServiceCollection services) => services
        .AddSingleton<PageContentReader>()
        .AddScoped<ListPagesHandler>()
        .AddScoped<GetPageHandler>()
        .AddScoped<CreatePageHandler>()
        .AddScoped<EditPageHandler>()
        .AddScoped<DeletePageHandler>()
        .AddScoped<ListRevisionsHandler>()
        .AddScoped<RestoreRevisionHandler>();
}
