namespace WikiNatin.Web.Features.Search;

public static class SearchServices
{
    public static IServiceCollection AddSearch(this IServiceCollection services) => services
        .AddScoped<GetSearchPlaceHandler>()
        .AddScoped<SearchWordsReader>()
        .AddScoped<SearchPagesHandler>()
        .AddScoped<RecordSearchHandler>()
        .AddScoped<RecordOpenedHandler>()
        .AddScoped<ListSearchesHandler>()
        .AddScoped<ExportSearchesHandler>()
        .AddScoped<DeleteSearchHandler>()
        .AddScoped<GetVariantsHandler>()
        .AddScoped<SaveVariantsHandler>();
}
