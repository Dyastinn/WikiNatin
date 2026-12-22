namespace WikiNatin.Web.Features.Sections;

public static class SectionServices
{
    public static IServiceCollection AddSections(this IServiceCollection services) => services
        .AddScoped<CheckPlaceHandler>()
        .AddScoped<HoldPlaceHandler>()
        .AddScoped<CreateSectionHandler>()
        .AddScoped<RenameSectionHandler>()
        .AddScoped<CountInsideHandler>()
        .AddScoped<DeleteSectionHandler>()
        .AddScoped<GetSectionHandler>()
        .AddScoped<GetPathHandler>()
        .AddScoped<ListChildrenHandler>()
        .AddScoped<GetTreeHandler>();
}
