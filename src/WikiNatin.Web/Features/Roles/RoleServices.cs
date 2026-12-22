namespace WikiNatin.Web.Features.Roles;

public static class RoleServices
{
    public static IServiceCollection AddRoles(this IServiceCollection services) => services
        .AddScoped<ListRolesHandler>()
        .AddScoped<GetRoleHandler>()
        .AddScoped<CreateRoleHandler>()
        .AddScoped<RenameRoleHandler>()
        .AddScoped<ListMembersHandler>()
        .AddScoped<ListOtherUsersHandler>()
        .AddScoped<SetMemberHandler>()
        .AddScoped<DeleteRoleHandler>()
        .AddScoped<ListRoleChoicesHandler>()
        .AddScoped<SetUserRolesHandler>();
}
