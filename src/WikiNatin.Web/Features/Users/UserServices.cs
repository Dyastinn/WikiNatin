namespace WikiNatin.Web.Features.Users;

public static class UserServices
{
    public static IServiceCollection AddUsers(this IServiceCollection services) => services
        .AddScoped<ListUsersHandler>()
        .AddScoped<GetUserHandler>()
        .AddScoped<CreateUserHandler>()
        .AddScoped<EditUserHandler>()
        .AddScoped<SetWindowsAccountHandler>()
        .AddScoped<DisableUserHandler>()
        .AddScoped<ResetPasswordHandler>()
        .AddScoped<DisconnectUserHandler>();
}
