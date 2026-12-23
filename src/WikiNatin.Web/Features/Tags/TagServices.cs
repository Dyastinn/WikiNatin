namespace WikiNatin.Web.Features.Tags;

public static class TagServices
{
    public static IServiceCollection AddTags(this IServiceCollection services) => services
        .AddScoped<ReadTagNamesHandler>()
        .AddScoped<PutTagsHandler>()
        .AddScoped<ListPageTagsHandler>()
        .AddScoped<SuggestTagsHandler>()
        .AddScoped<GetTagHandler>()
        .AddScoped<ListTaggedPagesHandler>();
}
