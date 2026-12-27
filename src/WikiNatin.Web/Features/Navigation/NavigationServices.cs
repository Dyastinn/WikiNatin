namespace WikiNatin.Web.Features.Navigation;

// What helps people find their way, on the pages of many features: the sidebar, the path above a title, and lists of
// items from different places. It uses no other feature, so every feature can use it.
public static class NavigationServices
{
    public static IServiceCollection AddNavigation(this IServiceCollection services) => services
        .AddScoped<GetTreeHandler>()
        .AddScoped<GetPathHandler>()
        .AddScoped<ListAboveHandler>()
        .AddScoped<AddPlacesHandler>();
}
