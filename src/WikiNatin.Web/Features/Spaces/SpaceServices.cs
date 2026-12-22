namespace WikiNatin.Web.Features.Spaces;

public static class SpaceServices
{
    public static IServiceCollection AddSpaces(this IServiceCollection services) => services
        .AddScoped<SpaceSlugSaver>()
        .AddScoped<ListSpacesHandler>()
        .AddScoped<GetSpaceHandler>()
        .AddScoped<CreateSpaceHandler>()
        .AddScoped<EditSpaceHandler>()
        .AddScoped<DeleteSpaceHandler>();
}
