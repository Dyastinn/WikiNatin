using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;

namespace WikiNatin.IntegrationTests.Accounts;

public class SetupTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Password = "correct horse battery";

    private TestApp app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync(isSetUp: false);
        client = app.CreateClient();
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task First_account_is_admin_and_can_use_its_password()
    {
        var response = await SubmitAsync(("Form.Name", " Ana "), ("Form.Email", " Ana@Example.com "));

        Assert.Equal("/", response.RequestMessage!.RequestUri!.AbsolutePath);
        var home = await response.Content.ReadAsStringAsync();
        Assert.Contains("Admin account created", home);
        Assert.Contains("action=\"/signout\"", home);
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = await users.FindByEmailAsync("ana@example.com");
        Assert.Equal(("Ana", "Ana@Example.com", "Ana@Example.com"), (user!.Name, user.Email, user.UserName));
        Assert.Equal(["Admin"], await users.GetRolesAsync(user));
        Assert.True(await users.CheckPasswordAsync(user, Password));
        Assert.False(await users.CheckPasswordAsync(user, Password + "!"));
        Assert.DoesNotContain(Password, user.PasswordHash);
        Assert.True(user.LockoutEnabled);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/spaces/new")]
    [InlineData("/spaces/1")]
    [InlineData("/pages/1")]
    [InlineData("/sections/tree/1")]
    [InlineData("/styleguide")]
    public async Task Every_page_leads_to_setup_until_there_is_an_account(string address)
    {
        var response = await client.GetAsync(address);

        Assert.Equal("/setup", response.RequestMessage!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Health_and_styles_work_before_setup()
    {
        Assert.Equal("Healthy", await client.GetStringAsync("/health"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/css/base.css")).StatusCode);
    }

    [Fact]
    public async Task Setup_is_gone_once_there_is_an_account()
    {
        await SubmitAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/setup")).StatusCode);
        var second = await client.PostAsync("/setup", new FormUrlEncodedContent(await GetFieldsAsync("/spaces/new")));
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task Sending_setup_at_the_same_moment_makes_one_account()
    {
        var results = await Task.WhenAll(Enumerable.Range(1, 5).Select(async number =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<CreateFirstAdminHandler>().HandleAsync(
                new CreateFirstAdminCommand($"Person {number}", $"{number}@example.com", Password), CancellationToken.None);
        }));

        Assert.Single(results, result => result == CreateFirstAdminResult.Created);
        Assert.Equal(4, results.Count(result => result == CreateFirstAdminResult.AlreadySetUp));
        Assert.Equal(1, await CountUsersAsync());
    }

    [Theory]
    [InlineData("Form.Name", " ", "Enter a name.")]
    [InlineData("Form.Email", "", "Enter an email.")]
    [InlineData("Form.Email", "ana", "Enter a valid email.")]
    [InlineData("Form.Password", "", "Enter a password.")]
    [InlineData("Form.Password", "elevenchars", "Use 12 to 128 characters.")]
    [InlineData("Form.Password", "Qwerty123456", "easy to guess")]
    [InlineData("Form.RepeatPassword", "something else", "The passwords are not the same.")]
    public async Task Bad_input_is_refused(string field, string value, string error)
    {
        var response = await SubmitAsync(error == "easy to guess"
            ? [(field, value), ("Form.RepeatPassword", value)]
            : [(field, value)]);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains(error, html);
        Assert.DoesNotContain(Password, html);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    public async Task Too_long_and_tampered_input_is_refused()
    {
        var tooLong = new string('a', 201);
        var longPassword = new string('a', 129);

        Assert.Contains("Use up to 200 characters.", await ReadAsync(("Form.Name", tooLong)));
        Assert.Contains("Use up to 200 characters.", await ReadAsync(("Form.Email", tooLong + "@example.com")));
        Assert.Contains("Use 12 to 128 characters.",
            await ReadAsync(("Form.Password", longPassword), ("Form.RepeatPassword", longPassword)));
        var tampered = await client.SubmitMultipartFormAsync("/setup", [.. Fields(("Form.Name", "a\0b"))]);
        Assert.Contains("This text has a character", await tampered.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsync("/setup", new FormUrlEncodedContent([]))).StatusCode);
        Assert.Equal(0, await CountUsersAsync());

        async Task<string> ReadAsync(params (string, string)[] changes) =>
            await (await SubmitAsync(changes)).Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Email_with_unusual_characters_works()
    {
        await SubmitAsync(("Form.Email", "o'neil+wiki@example.com"));

        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task Spaces_from_before_there_were_accounts_stay()
    {
        await app.CreateSpaceAsync("Network");

        var response = await SubmitAsync();

        Assert.Contains(">Network</a>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Setup_without_a_database_leads_to_a_page_that_says_so()
    {
        await using var broken = new TestApp();

        var response = await broken.CreateClient().GetAsync("/setup");

        Assert.Equal("/signin", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("alert-error", await response.Content.ReadAsStringAsync());
    }

    // A correct form, except for the changes.
    private Task<HttpResponseMessage> SubmitAsync(params (string, string)[] changes) =>
        client.SubmitFormAsync("/setup", [.. Fields(changes)]);

    private static IEnumerable<(string Name, string Value)> Fields(params (string Name, string Value)[] changes)
    {
        var fields = new Dictionary<string, string>
        {
            ["Form.Name"] = "Ana",
            ["Form.Email"] = "ana@example.com",
            ["Form.Password"] = Password,
            ["Form.RepeatPassword"] = Password,
        };
        foreach (var (name, value) in changes)
        {
            fields[name] = value;
        }

        return fields.Select(field => (field.Key, field.Value));
    }

    // With the token of another page, because the setup page is gone.
    private async Task<IEnumerable<KeyValuePair<string, string>>> GetFieldsAsync(string tokenPage)
    {
        var token = System.Text.RegularExpressions.Regex.Match(
            await client.GetStringAsync(tokenPage), "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        return Fields().Append(("__RequestVerificationToken", token))
            .Select(field => KeyValuePair.Create(field.Item1, field.Item2));
    }

    private async Task<int> CountUsersAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Users.CountAsync();
    }
}
