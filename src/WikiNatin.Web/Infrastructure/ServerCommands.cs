using WikiNatin.Web.Features.Users;

namespace WikiNatin.Web.Infrastructure;

// Commands for the person who runs the server, instead of starting the app:
//   dotnet WikiNatin.Web.dll reset-password ana@example.com
// Whoever can run this can also read the database, so it asks for no password.
public static class ServerCommands
{
    public static bool IsCommand(string[] args) => args is ["reset-password", ..];

    // Returns 0 when it worked, like other command-line programs.
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        if (args is not ["reset-password", var email])
        {
            await output.WriteLineAsync("Use: reset-password <email>");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var password = await scope.ServiceProvider.GetRequiredService<ResetPasswordHandler>()
            .HandleAsync(new ResetPasswordOnServerCommand(email), CancellationToken.None);
        if (password is null)
        {
            await output.WriteLineAsync("No user has this email.");
            return 1;
        }

        await output.WriteLineAsync($"Temporary password: {password.Password}");
        return 0;
    }
}
