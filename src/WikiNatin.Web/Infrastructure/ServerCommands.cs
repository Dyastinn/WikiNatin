using WikiNatin.Web.Features.Users;

namespace WikiNatin.Web.Infrastructure;

// Commands for the person who runs the server, instead of starting the app:
//   dotnet WikiNatin.Web.dll reset-password ana@example.com
//   dotnet WikiNatin.Web.dll test-email ana@example.com
// Whoever can run this can also read the database, so it asks for no password.
public static class ServerCommands
{
    public static bool IsCommand(string[] args) => args is ["reset-password" or "test-email", ..];

    // Returns 0 when it worked, like other command-line programs.
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        await using var scope = services.CreateAsyncScope();
        switch (args)
        {
            case ["reset-password", var email]:
                return await ResetPasswordAsync(scope.ServiceProvider, email, output);

            case ["test-email", var email]:
                return await SendTestAsync(scope.ServiceProvider, email, output);

            default:
                await output.WriteLineAsync($"Use: {args[0]} <email>");
                return 1;
        }
    }

    private static async Task<int> ResetPasswordAsync(IServiceProvider services, string email, TextWriter output)
    {
        var password = await services.GetRequiredService<ResetPasswordHandler>()
            .HandleAsync(new ResetPasswordOnServerCommand(email), CancellationToken.None);
        if (password is null)
        {
            await output.WriteLineAsync("No user has this email.");
            return 1;
        }

        await output.WriteLineAsync($"Temporary password: {password.Password}");
        return 0;
    }

    // Says exactly what is wrong, which the app itself can't do: a log should have no addresses in it.
    private static async Task<int> SendTestAsync(IServiceProvider services, string email, TextWriter output)
    {
        try
        {
            var mail = services.GetRequiredService<MailSender>();
            if (!mail.IsOn)
            {
                await output.WriteLineAsync("Email is not set up. Set SMTP_HOST in .env.");
                return 1;
            }

            await mail.SendAsync(email, "Test from WikiNatin", "The email settings of WikiNatin work.", CancellationToken.None);
            await output.WriteLineAsync("Sent. Look in the mailbox, and in its spam.");
            return 0;
        }
        catch (Exception error)
        {
            await output.WriteLineAsync($"Could not send it: {error.Message}");
            return 1;
        }
    }
}
