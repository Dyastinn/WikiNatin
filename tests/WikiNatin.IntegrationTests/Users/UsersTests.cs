using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Users;

namespace WikiNatin.IntegrationTests.Users;

public class UsersTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task New_user_can_sign_in_with_the_temporary_password()
    {
        var password = await CreateAsync("Ben <b>", "Ben@example.com");

        Assert.Matches("^[a-z2-9]{4}(-[a-z2-9]{4}){3}$", password);
        Assert.True(await CanSignInAsync("ben@example.com", password));
        var list = await client.GetStringAsync("/users");
        Assert.Contains("Ben &lt;b&gt;", list);
        Assert.DoesNotContain(password, list);
    }

    [Fact]
    public async Task Changed_name_and_email_count_right_away()
    {
        var password = await CreateAsync("Ben", "ben@example.com");
        var id = await GetIdAsync("ben@example.com");

        var response = await client.SubmitFormAsync(
            $"/users/edit/{id}", ("Form.Name", " Benjie "), ("Form.Email", " benjie@example.com "));

        Assert.Contains("User saved", await response.Content.ReadAsStringAsync());
        Assert.Contains(">Benjie</a>", await client.GetStringAsync("/users"));
        Assert.False(await CanSignInAsync("ben@example.com", password));
        Assert.True(await CanSignInAsync("benjie@example.com", password));

        // Nobody has the old email anymore, so someone else can get it.
        await CreateAsync("Bea", "ben@example.com");
        Assert.Contains(">Bea</a>", await client.GetStringAsync("/users"));
    }

    [Fact]
    public async Task Disabled_user_is_out_on_the_next_request_and_can_be_enabled_again()
    {
        var password = await CreateAsync("Ben", "ben@example.com");
        var id = await GetIdAsync("ben@example.com");
        var ben = app.CreateSignedOutClient();
        await SignInAsync(ben, "ben@example.com", password);
        Assert.Equal("/account", await GetPathAsync(ben, "/"));

        await SetDisabledAsync(id, true);
        Assert.Equal("/signin", await GetPathAsync(ben, "/"));
        Assert.False(await CanSignInAsync("ben@example.com", password));
        Assert.Contains("Disabled</span>", await client.GetStringAsync("/users"));

        await SetDisabledAsync(id, false);
        Assert.Equal("/signin", await GetPathAsync(ben, "/"));
        Assert.True(await CanSignInAsync("ben@example.com", password));
    }

    [Fact]
    public async Task Admin_cannot_disable_themselves()
    {
        var self = await GetIdAsync(null);

        Assert.DoesNotContain("/users/disable/", await client.GetStringAsync($"/users/edit/{self}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await SetDisabledAsync(self, true)).StatusCode);
        Assert.Equal("/users", await GetPathAsync(client, "/users"));
    }

    [Fact]
    public async Task Admins_who_disable_each_other_at_the_same_moment_leave_one()
    {
        for (var round = 0; round < 5; round++)
        {
            await app.CreateUserAsync($"Admin {round}", isAdmin: true);
            var admins = await GetActiveAdminsAsync();
            Assert.Equal(2, admins.Count);

            var results = await Task.WhenAll(
                DisableAsync(admins[0], admins[1]), DisableAsync(admins[1], admins[0]));

            Assert.Equal([DisableUserResult.Saved, DisableUserResult.NotAllowed], results.Order());
            Assert.Single(await GetActiveAdminsAsync());
        }
    }

    [Fact]
    public async Task Others_cannot_open_or_change_users()
    {
        await CreateAsync("Ben", "ben@example.com");
        var id = await GetIdAsync("ben@example.com");
        var other = app.CreateSignedOutClient();
        other.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        var home = await other.GetStringAsync("/");
        Assert.DoesNotContain("href=\"/users\"", home);
        Assert.Contains("href=\"/users\"", await client.GetStringAsync("/"));

        foreach (var address in new[] { "/users", "/users/new", $"/users/edit/{id}", $"/users/disable/{id}" })
        {
            Assert.Equal((address, HttpStatusCode.Forbidden), (address, (await other.GetAsync(address)).StatusCode));
            var post = await other.PostAsync(address, new FormUrlEncodedContent(
            [
                KeyValuePair.Create("__RequestVerificationToken", GetToken(home)),
                KeyValuePair.Create("Form.Name", "Changed"),
                KeyValuePair.Create("Form.Email", "changed@example.com"),
                KeyValuePair.Create("IsDisabled", "true"),
            ]));
            Assert.Equal((address, HttpStatusCode.Forbidden), (address, post.StatusCode));
        }

        Assert.DoesNotContain("Changed", await client.GetStringAsync("/users"));
    }

    [Theory]
    [InlineData("", "ben@example.com", "Enter a name.")]
    [InlineData("Ben", "", "Enter an email.")]
    [InlineData("Ben", "ben", "Enter a valid email.")]
    [InlineData("Ben", "TAKEN@example.com", "Another user has this email.")]
    public async Task Bad_input_is_refused(string name, string email, string error)
    {
        await CreateAsync("Taken", "taken@example.com");
        await CreateAsync("Cora", "cora@example.com");
        var cora = await GetIdAsync("cora@example.com");

        foreach (var address in new[] { "/users/new", $"/users/edit/{cora}" })
        {
            var response = await client.SubmitFormAsync(address, ("Form.Name", name), ("Form.Email", email));

            Assert.Contains(error, await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(3, (await ReadUsersAsync()).Count);
        Assert.Contains("cora@example.com", await client.GetStringAsync("/users"));
    }

    [Fact]
    public async Task Same_email_at_the_same_moment_makes_one_user()
    {
        var results = await Task.WhenAll(Enumerable.Range(1, 5).Select(async _ =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<CreateUserHandler>()
                .HandleAsync(new CreateUserCommand("Ben", "ben@example.com", [], app.AdminId), CancellationToken.None);
        }));

        Assert.Single(results, created => created.User is not null);
        Assert.Equal(2, (await ReadUsersAsync()).Count);
    }

    [Fact]
    public async Task Missing_users_and_wrong_requests_are_refused()
    {
        var self = await GetIdAsync(null);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/users/edit/999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetDisabledAsync(999, true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/users/disable/{self}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsync("/users/new", new FormUrlEncodedContent([]))).StatusCode);
    }

    [Fact]
    public async Task Long_list_has_numbered_pages()
    {
        for (var number = 1; number <= TableSize.Default; number++)
        {
            await app.CreateUserAsync($"Person {number:000}");
        }

        var first = await client.GetStringAsync("/users");
        Assert.Contains("1–10 of 11", WebUtility.HtmlDecode(first));
        Assert.DoesNotContain(">Test user</a>", first);

        foreach (var address in new[] { "/users?p=2", "/users?p=99" })
        {
            var last = await client.GetStringAsync(address);
            Assert.Contains("11–11 of 11", WebUtility.HtmlDecode(last));
            Assert.Contains(">Test user</a>", last);
        }

        // The search stays when going to the next page.
        await app.CreateUserAsync("Person 999");
        Assert.Contains("href=\"?p=2&amp;size=10&amp;q=e%20p\"", await client.GetStringAsync("/users?q=e%20p"));

        foreach (var size in new[] { "25", "all" })
        {
            var html = await client.GetStringAsync($"/users?size={size}");
            Assert.Contains("1–12 of 12", WebUtility.HtmlDecode(html));
            Assert.Contains($"<option value=\"{size}\" selected=\"selected\">", html);
        }
    }

    [Theory]
    [InlineData("reyes", "Ana Reyes")]
    [InlineData("REYES ana", "Ana Reyes")]
    [InlineData("santos@", "Ben <b>")]
    [InlineData("peñ", "Cora Peña")]
    [InlineData("100%", "100% Bot")]
    [InlineData("a_b", "a_b")]
    [InlineData("\\", "Back\\slash")]
    public async Task Search_finds_a_part_of_the_name_or_email(string words, string expected)
    {
        await CreateAsync("Ana Reyes", "ana@example.com");
        await CreateAsync("Ben <b>", "santos@example.com");
        await CreateAsync("Cora Peña", "cora@example.com");
        await CreateAsync("100% Bot", "bot@example.com");
        await CreateAsync("a_b", "under@example.com");
        await CreateAsync("Back\\slash", "slash@example.com");

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/users?q={Uri.EscapeDataString(words)}"));

        Assert.Contains("1–1 of 1", html);
        Assert.Contains($">{expected}</a>", html);
    }

    [Fact]
    public async Task Strange_searches_give_no_error()
    {
        Assert.Contains("Nothing found.", await client.GetStringAsync("/users?q=nobody"));
        Assert.Contains("Nothing found.", await client.GetStringAsync($"/users?q={new string('a', 5000)}"));
        Assert.Contains("Test user", await client.GetStringAsync("/users?q=%20%00%20"));

        var html = await client.GetStringAsync("/users?q=%22%3E%3Cscript%3Ealert(1)%3C/script%3E");
        Assert.DoesNotContain("<script>alert(1)", html);
    }

    private async Task<string> CreateAsync(string name, string email)
    {
        var response = await client.SubmitFormAsync("/users/new", ("Form.Name", name), ("Form.Email", email));
        Assert.True(response.Headers.CacheControl!.NoStore);
        return Regex.Match(await response.Content.ReadAsStringAsync(), "<code>([^<]+)</code>").Groups[1].Value;
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient browser, string email, string password) =>
        browser.SubmitFormAsync("/signin", ("Form.Email", email), ("Form.Password", password));

    private async Task<bool> CanSignInAsync(string email, string password) =>
        (await SignInAsync(app.CreateSignedOutClient(), email, password)).RequestMessage!.RequestUri!.AbsolutePath != "/signin";

    private static async Task<string> GetPathAsync(HttpClient browser, string address) =>
        (await browser.GetAsync(address)).RequestMessage!.RequestUri!.AbsolutePath;

    private async Task<HttpResponseMessage> SetDisabledAsync(long id, bool isDisabled) =>
        await client.PostAsync($"/users/disable/{id}", new FormUrlEncodedContent(
        [
            KeyValuePair.Create("IsDisabled", $"{isDisabled}"),
            KeyValuePair.Create("__RequestVerificationToken", GetToken(await client.GetStringAsync("/users/new"))),
        ]));

    private async Task<DisableUserResult> DisableAsync(long id, long actor)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DisableUserHandler>()
            .HandleAsync(new DisableUserCommand(id, true, actor), CancellationToken.None);
    }

    private static string GetToken(string html) =>
        Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;

    // Without an email, the user the tests are signed in as.
    private async Task<long> GetIdAsync(string? email) => (await ReadUsersAsync())
        .Single(user => email is null ? user.Name == "Test user" : user.Email!.Equals(email, StringComparison.OrdinalIgnoreCase)).Id;

    private async Task<List<long>> GetActiveAdminsAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        return await db.Users
            .Where(user => user.DisabledAt == null && db.UserRoles.Any(member => member.UserId == user.Id))
            .Select(user => user.Id).ToListAsync();
    }

    private async Task<List<User>> ReadUsersAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Users.ToListAsync();
    }
}
