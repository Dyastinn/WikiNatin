using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests;

// Plays IIS with Windows authentication, and an Active Directory with three accounts. A browser on a computer of the company
// sends its account in the header "Test-Windows". tests/install-on-windows-test.ps1 does the same with the real ones.
public static class FakeWindows
{
    public const string Header = "Test-Windows";

    public static readonly Dictionary<string, string> Accounts = new(StringComparer.OrdinalIgnoreCase)
    {
        [@"EXAMPLE\ben"] = "S-1-5-21-1-1-1-1001",
        [@"EXAMPLE\cora"] = "S-1-5-21-1-1-1-1002",
        [@"EXAMPLE\eve<b>"] = "S-1-5-21-1-1-1-1003",
    };

    public static void Add(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<WindowsAccounts, Directory>());
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, Handler>(WindowsLogin.Scheme, null);
        services.AddSingleton<IStartupFilter, SaysWhoItIs>();
    }

    private static ClaimsPrincipal? Read(Microsoft.AspNetCore.Http.HttpRequest request) =>
        request.Headers[Header].ToString() is { Length: > 0 } name
            ? new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.PrimarySid, Accounts[name])], "Negotiate"))
            : null;

    private class Directory() : WindowsAccounts(NullLogger<WindowsAccounts>.Instance)
    {
        public override WindowsAccount? Find(string name) => Accounts.TryGetValue(name, out var id)
            ? new WindowsAccount(id, Accounts.Single(account => account.Value == id).Key)
            : null;
    }

    private class Handler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Read(Request) is { } person ? AuthenticateResult.Success(new AuthenticationTicket(person, Scheme.Name)) : AuthenticateResult.NoResult());

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.Headers[HeaderNames.WWWAuthenticate] = "Negotiate";
            return base.HandleChallengeAsync(properties);
        }
    }

    // IIS already says who it is before the app begins.
    private class SaysWhoItIs : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.User = Read(context.Request) ?? context.User;
                return following(context);
            });
            next(app);
        };
    }
}
