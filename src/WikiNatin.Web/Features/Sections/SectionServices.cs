namespace WikiNatin.Web.Features.Sections;

public static class SectionServices
{
    public static IServiceCollection AddSections(this IServiceCollection services) => services
        .AddScoped<CheckPlaceHandler>()
        .AddScoped<CreateSectionHandler>()
        .AddScoped<GetSectionHandler>()
        .AddScoped<GetPathHandler>()
        .AddScoped<ListChildrenHandler>()
        .AddScoped<GetTreeHandler>();
}
