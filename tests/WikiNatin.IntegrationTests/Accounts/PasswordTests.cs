using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;
using WikiNatin.Web.Features.Users;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests.Accounts;

public class PasswordTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Email = "ben@example.com";
    private const string NewPassword = "correct horse battery";

    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient ben = null!;
    private string temporary = null!;
    private long id;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        await using var scope = app.Services.CreateAsyncScope();

        // Able to create spaces, so only the temporary password stands in the way.
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var role = new Role { Name = "Writers", CanCreateSpaces = true };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        var created = await scope.ServiceProvider.GetRequiredService<CreateUserHandler>()
            .HandleAsync(new CreateUserCommand("Ben", Email, [role.Id], app.AdminId), CancellationToken.None);
        (id, temporary) = (created.User!.Id, created.User.TemporaryPassword);
        ben = await SignInAsync(temporary);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Temporary_password_allows_nothing_except_changing_it()
    {
        var space = await app.CreateSpaceAsync("Secret");
        var token = GetToken(await ben.GetStringAsync("/account"));

        foreach (var address in new[] { "/", $"/spaces/{space}", "/spaces/new", "/sections/tree/1" })
        {
            Assert.Equal((address, "/account"), (address, await GetPathAsync(ben, address)));
        }

        var post = await ben.PostAsync("/spaces/new", new FormUrlEncodedContent(
            [KeyValuePair.Create("Form.Name", "Mine"), KeyValuePair.Create("__RequestVerificationToken", token)]));
        Assert.Equal("/account", post.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("Mine", await admin.GetStringAsync("/spaces"));
        Assert.Contains("temporary", await ben.GetStringAsync("/account"));
    }

    [Fact]
    public async Task Changing_it_opens_the_wiki_and_signs_out_everywhere_else()
    {
        var elsewhere = await SignInAsync(temporary);

        var response = await ChangeAsync(ben, temporary, NewPassword);

        Assert.Equal("/", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Password changed", await response.Content.ReadAsStringAsync());
        Assert.Equal("/spaces/new", await GetPathAsync(ben, "/spaces/new"));
        Assert.Equal("/signin", await GetPathAsync(elsewhere, "/"));
        Assert.Equal("/signin", await GetPathAsync(await SignInAsync(temporary), "/"));
        Assert.Equal("/", await GetPathAsync(await SignInAsync(NewPassword), "/"));
    }

    [Theory]
    [InlineData("not my password", NewPassword, NewPassword, "This is not your current password.")]
    [InlineData(null, "short", "short", "Use 12 to 128 characters.")]
    [InlineData(null, NewPassword, "something else", "The passwords are not the same.")]
    [InlineData(null, "123456qwerty", "123456qwerty", "easy to guess")]
    [InlineData(null, "BEN@example.com", "BEN@example.com", "easy to guess")]
    [InlineData(null, "aaaaaaaaaaaa", "aaaaaaaaaaaa", "easy to guess")]
    [InlineData(null, null, null, "not the current one")]
    public async Task Bad_input_is_refused(string? current, string? password, string? repeat, string error)
    {
        var response = await ChangeAsync(ben, current ?? temporary, password ?? temporary, repeat ?? temporary);

        Assert.Contains(error, await response.Content.ReadAsStringAsync());
        Assert.Equal("/account", await GetPathAsync(ben, "/"));
        Assert.Equal("/account", await GetPathAsync(await SignInAsync(temporary), "/"));
    }

    [Fact]
    public async Task Guessing_the_current_password_locks_the_account()
    {
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await ChangeAsync(ben, "not my password", NewPassword);
        }

        var response = await ChangeAsync(ben, temporary, NewPassword);

        Assert.Contains("This is not your current password.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Own_name_can_be_changed_and_counts_right_away()
    {
        // Not before choosing a password.
        await ben.SubmitFormAsync("/account?handler=Profile", ("Profile.Name", "Too early"));
        Assert.DoesNotContain("Too early", await admin.GetStringAsync("/users"));

        await ChangeAsync(ben, temporary, NewPassword);
        var response = await ben.SubmitFormAsync("/account?handler=Profile", ("Profile.Name", " Benjie <b> "));

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal("/account", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Profile saved", html);
        Assert.Contains("value=\"Benjie &lt;b&gt;\"", html);
        Assert.Contains("You sign in with ben@example.com.", html);
        Assert.Contains(">Benjie &lt;b&gt;</a>", await admin.GetStringAsync("/users"));
        Assert.Contains(">Test user</a>", await admin.GetStringAsync("/users"));

        foreach (var (name, error) in new[]
        {
            (" ", "Enter a name."), (new string('a', 201), "Use up to 200 characters."), ("a\0b", "can&#x27;t be saved"),
        })
        {
            var refused = await ben.SubmitMultipartFormAsync("/account?handler=Profile", ("Profile.Name", name));
            Assert.Contains(error, await refused.Content.ReadAsStringAsync());
        }

        Assert.Contains(">Benjie &lt;b&gt;</a>", await admin.GetStringAsync("/users"));
    }

    [Fact]
    public async Task Changing_the_password_later_stays_on_the_page()
    {
        await ChangeAsync(ben, temporary, NewPassword);

        var response = await ChangeAsync(ben, NewPassword, "another good password");

        Assert.Equal("/account", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Password changed", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_can_reset_a_password()
    {
        await ChangeAsync(ben, temporary, NewPassword);

        var response = await ResetAsync(admin, id);

        var reset = Regex.Match(await response.Content.ReadAsStringAsync(), "<code>([^<]+)</code>").Groups[1].Value;
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("/signin", await GetPathAsync(ben, "/"));
        Assert.Equal("/signin", await GetPathAsync(await SignInAsync(NewPassword), "/"));
        Assert.Equal("/account", await GetPathAsync(await SignInAsync(reset), "/"));
    }

    [Fact]
    public async Task Reset_is_refused_for_others_for_yourself_and_for_nobody()
    {
        await ChangeAsync(ben, temporary, NewPassword);
        var self = await GetOwnIdAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await ResetAsync(ben, self)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(admin, self)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ResetAsync(admin, 999)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/users/reset-password/{id}")).StatusCode);
        Assert.Equal("/", await GetPathAsync(ben, "/"));
    }

    // For an Admin who forgot their password.
    [Fact]
    public async Task Command_on_the_server_resets_a_password_and_opens_a_locked_account()
    {
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await SignInAsync("not my password");
        }

        var output = new StringWriter();
        var result = await ServerCommands.RunAsync(app.Services, ["reset-password", "BEN@example.com"], output);

        Assert.Equal(0, result);
        var reset = Regex.Match(output.ToString(), "Temporary password: (\\S+)").Groups[1].Value;
        Assert.Equal("/account", await GetPathAsync(await SignInAsync(reset), "/"));
        Assert.Equal(1, await ServerCommands.RunAsync(app.Services, ["reset-password", "nobody@example.com"], output));
        Assert.Equal(1, await ServerCommands.RunAsync(app.Services, ["reset-password"], output));
        Assert.False(ServerCommands.IsCommand(["--urls", "http://localhost"]));
    }

    private async Task<HttpClient> SignInAsync(string password)
    {
        var client = app.CreateSignedOutClient();
        await client.SubmitFormAsync("/signin", ("Form.Email", Email), ("Form.Password", password));
        return client;
    }

    private static Task<HttpResponseMessage> ChangeAsync(
        HttpClient client, string current, string password, string? repeat = null) =>
        client.SubmitFormAsync("/account?handler=Password",
            ("Form.CurrentPassword", current), ("Form.NewPassword", password), ("Form.RepeatPassword", repeat ?? password));

    private static async Task<HttpResponseMessage> ResetAsync(HttpClient client, long user) =>
        await client.PostAsync($"/users/reset-password/{user}", new FormUrlEncodedContent(
            [KeyValuePair.Create("__RequestVerificationToken", GetToken(await client.GetStringAsync("/account")))]));

    private async Task<long> GetOwnIdAsync() => long.Parse(Regex.Match(
        await admin.GetStringAsync("/users"), "href=\"/users/edit/(\\d+)\">(?:(?!</a>).)*Test user", RegexOptions.Singleline).Groups[1].Value);

    private static async Task<string> GetPathAsync(HttpClient client, string address) =>
        (await client.GetAsync(address)).RequestMessage!.RequestUri!.AbsolutePath;

    private static string GetToken(string html) =>
        Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
}
