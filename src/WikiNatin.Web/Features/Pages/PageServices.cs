namespace WikiNatin.Web.Features.Pages;

public static class PageServices
{
    public static IServiceCollection AddPages(this IServiceCollection services) => services
        .AddSingleton<PageContentReader>()
        .AddScoped<ReadContentHandler>()
        .AddScoped<GetPageHandler>()
        .AddScoped<GetPageTextHandler>()
        .AddScoped<GetNeighborsHandler>()
        .AddScoped<CreatePageHandler>()
        .AddScoped<EditPageHandler>()
        .AddScoped<DeletePageHandler>()
        .AddScoped<ListRevisionsHandler>()
        .AddScoped<RestoreRevisionHandler>()
        .AddScoped<ListUpdatedHandler>()
        .AddScoped<ListDraftsHandler>()
        .AddScoped<GetDraftHandler>()
        .AddScoped<SaveDraftHandler>()
        .AddScoped<DeleteDraftHandler>();
}
