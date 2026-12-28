namespace WikiNatin.Web.Features.Accounts;

public static class AccountServices
{
    public static IServiceCollection AddAccounts(this IServiceCollection services) => services
        .AddSingleton<SetupState>()
        .AddSingleton(new AddressLimit(TimeProvider.System))
        .AddScoped<IsSetUpHandler>()
        .AddScoped<CreateFirstAdminHandler>()
        .AddScoped<SetupFilter>()
        .AddScoped<SignInHandler>()
        .AddScoped<SignInWithCompanyHandler>()
        .AddScoped<SignInWithWindowsHandler>()
        .AddScoped<StartWorkSessionHandler>()
        .AddSingleton<ResetLinkQueue>()
        .AddSingleton<ResetLinkLimit>()
        .AddScoped<ResetLinks>()
        .AddScoped<SendResetLinkHandler>()
        .AddScoped<SetForgottenPasswordHandler>()
        .AddHostedService<ResetLinkWorker>()
        .AddScoped<PasswordFilter>()
        .AddScoped<ChangeProfileHandler>()
        .AddScoped<ChangePasswordHandler>()
        .AddScoped<HasPasswordHandler>();
}
