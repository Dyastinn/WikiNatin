namespace WikiNatin.Web.Features.Search;

public static class SearchServices
{
    public static IServiceCollection AddSearch(this IServiceCollection services) => services
        .AddScoped<GetSearchPlaceHandler>()
        .AddScoped<SearchWordsReader>()
        .AddScoped<SearchPagesHandler>()
        .AddScoped<GetVariantsHandler>()
        .AddScoped<SaveVariantsHandler>();
}
