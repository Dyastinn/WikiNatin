namespace WikiNatin.Web.Features.Permissions;

public static class PermissionServices
{
    public static IServiceCollection AddPermissions(this IServiceCollection services) => services
        .AddScoped<NoAccessFilter>()
        .AddScoped<GetPlaceHandler>()
        .AddScoped<RequireAccessHandler>()
        .AddScoped<CanEditSomewhereHandler>()
        .AddScoped<ListGrantsHandler>()
        .AddScoped<ListAccessHandler>()
        .AddScoped<ListRoleItemsHandler>()
        .AddScoped<ListRoleSpacesHandler>()
        .AddScoped<SetGrantsHandler>()
        .AddScoped<GiveCreatorAccessHandler>()
        .AddScoped<SetRoleAccessHandler>();
}
