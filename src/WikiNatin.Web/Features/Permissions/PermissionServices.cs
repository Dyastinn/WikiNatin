namespace WikiNatin.Web.Features.Permissions;

public static class PermissionServices
{
    public static IServiceCollection AddPermissions(this IServiceCollection services) => services
        .AddScoped<GetPlaceHandler>()
        .AddScoped<ListGrantsHandler>()
        .AddScoped<ListGrantsAboveHandler>()
        .AddScoped<ListRoleItemsHandler>()
        .AddScoped<ListRoleSpacesHandler>()
        .AddScoped<SetGrantsHandler>()
        .AddScoped<SetPrivateHandler>()
        .AddScoped<SetRoleAccessHandler>();
}
