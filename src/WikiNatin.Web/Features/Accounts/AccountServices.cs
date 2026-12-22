namespace WikiNatin.Web.Features.Accounts;

public static class AccountServices
{
    public static IServiceCollection AddAccounts(this IServiceCollection services) => services
        .AddSingleton<SetupState>()
        .AddScoped<IsSetUpHandler>()
        .AddScoped<CreateFirstAdminHandler>()
        .AddScoped<SetupFilter>()
        .AddScoped<SignInHandler>()
        .AddScoped<PasswordFilter>()
        .AddScoped<ChangeProfileHandler>()
        .AddScoped<ChangePasswordHandler>();
}
