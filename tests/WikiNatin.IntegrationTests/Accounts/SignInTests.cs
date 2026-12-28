using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;

namespace WikiNatin.IntegrationTests.Accounts;

public class SignInTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Email = "ana@example.com";
    private const string Password = "correct horse battery";

    private TestApp app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync(isSetUp: false);
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CreateFirstAdminHandler>()
            .HandleAsync(new CreateFirstAdminCommand("Ana <b>", Email, Password), CancellationToken.None);
        client = app.CreateClient();
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Right_password_signs_in_and_signing_out_ends_it()
    {
        Assert.False(IsSignedIn(await client.GetStringAsync("/")));

        var home = await ReadAsync(SignInAsync(" ANA@example.com ", Password));
        Assert.True(IsSignedIn(home));
        Assert.Contains("Ana &lt;b&gt;", home);
        Assert.True(IsSignedIn(await client.GetStringAsync("/")));

        var signedOut = await SignOutAsync(home);
        Assert.Equal("/signin", signedOut.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.False(IsSignedIn(await client.GetStringAsync("/")));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        var wrong = await ReadAsync(SignInAsync(Email, "not the password"));
        var unknown = await ReadAsync(SignInAsync("ben@example.com", Password));

        Assert.Contains("Wrong email or password.", wrong);
        Assert.Contains("Wrong email or password.", unknown);
        Assert.DoesNotContain("not the password", wrong);
        Assert.False(IsSignedIn(await client.GetStringAsync("/")));
    }

    [Fact]
    public async Task Fifth_wrong_password_locks_the_account_for_fifteen_minutes()
    {
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await SignInAsync(Email, "not the password");
        }

        Assert.Contains("Wrong email or password.", await ReadAsync(SignInAsync(Email, Password)));
        var end = await ReadUserAsync(user => user.LockoutEnd);
        Assert.InRange(end!.Value, DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow.AddMinutes(15));

        await ChangeUserAsync(user => user.LockoutEnd = DateTimeOffset.UtcNow.AddSeconds(-1));
        Assert.True(IsSignedIn(await ReadAsync(SignInAsync(Email, Password))));
    }

    [Fact]
    public async Task One_address_can_try_twenty_times_on_all_accounts_together()
    {
        for (var attempt = 1; attempt <= 25; attempt++)
        {
            await SignOutAsync(await ReadAsync(SignInAsync(Email, Password))); // Right ones don't count.
        }

        for (var attempt = 1; attempt <= 20; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await SignInAsync($"user{attempt}@example.com", Password)).StatusCode);
        }

        var refused = await SignInAsync(Email, Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("Too many tries. Wait 5 minutes", await refused.Content.ReadAsStringAsync());
        Assert.False(IsSignedIn(await client.GetStringAsync("/")));

        app.Visitor = IPAddress.Parse("10.200.0.1");
        Assert.True(IsSignedIn(await ReadAsync(SignInAsync(Email, Password))));
    }

    [Fact]
    public async Task Signing_in_starts_counting_wrong_passwords_again()
    {
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await SignInAsync(Email, "not the password");
        }

        await SignInAsync(Email, Password);

        Assert.Equal(0, await ReadUserAsync(user => user.AccessFailedCount));
    }

    [Theory]
    [InlineData("/spaces/new", "/spaces/new")]
    [InlineData("https://example.com/", "/")]
    [InlineData("//example.com", "/")]
    [InlineData("/\\example.com", "/")]
    [InlineData("", "/")]
    public async Task Signing_in_goes_back_but_never_to_another_site(string returnUrl, string expected)
    {
        var direct = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await direct.SubmitFormAsync("/signin",
            ("Form.Email", Email), ("Form.Password", Password), ("ReturnUrl", returnUrl));
        var again = await direct.GetAsync($"/signin?returnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Equal(expected, response.Headers.Location!.OriginalString);
        Assert.Equal(expected, again.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Cookie_is_protected_and_only_stays_when_asked(string isRemembered, bool stays)
    {
        var direct = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await direct.SubmitFormAsync("/signin",
            ("Form.Email", Email), ("Form.Password", Password), ("Form.IsRemembered", isRemembered));

        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("wikinatin-sign-in="));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Equal(stays, cookie.Contains("expires="));
    }

    [Fact]
    public async Task New_name_shows_and_a_new_security_stamp_signs_out_on_the_next_request()
    {
        await SignInAsync(Email, Password);

        await ChangeUserAsync(user => user.Name = "Bea");
        Assert.Contains("Bea", await client.GetStringAsync("/"));

        await ChangeUserAsync(user => user.SecurityStamp = "changed");
        Assert.False(IsSignedIn(await client.GetStringAsync("/")));
    }

    // Otherwise every update of the app would sign everyone out.
    [Fact]
    public async Task Keys_are_kept_in_the_database()
    {
        await SignInAsync(Email, Password);

        await using var scope = app.Services.CreateAsyncScope();
        Assert.NotEmpty(await scope.ServiceProvider.GetRequiredService<WikiDbContext>().DataProtectionKeys.ToListAsync());
        await using var updated = new TestApp(app.Database);
        var text = app.Services.GetDataProtector("test").Protect("hello");
        Assert.Equal("hello", updated.Services.GetDataProtector("test").Unprotect(text));
    }

    [Fact]
    public async Task Empty_and_tampered_input_is_refused()
    {
        var empty = await ReadAsync(SignInAsync("", ""));
        var tooLong = await ReadAsync(SignInAsync(Email, new string('a', 129)));
        var tampered = await client.SubmitMultipartFormAsync("/signin", ("Form.Email", "a\0b"), ("Form.Password", "x"));

        Assert.Contains("Enter an email.", empty);
        Assert.Contains("Enter a password.", empty);
        Assert.Contains("Use up to 128 characters.", tooLong);
        Assert.Contains("This text has a character", await tampered.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, await PostNothingAsync("/signin"));

        await SignInAsync(Email, Password);
        Assert.Equal(HttpStatusCode.BadRequest, await PostNothingAsync("/signout"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/signout")).StatusCode);

        async Task<HttpStatusCode> PostNothingAsync(string address) =>
            (await client.PostAsync(address, new FormUrlEncodedContent([]))).StatusCode;
    }

    [Fact]
    public async Task Sign_in_without_a_database_says_so()
    {
        await using var broken = new TestApp();

        Assert.Contains("alert-error", await broken.CreateClient().GetStringAsync("/signin"));
    }

    private Task<HttpResponseMessage> SignInAsync(string email, string password) =>
        client.SubmitFormAsync("/signin", ("Form.Email", email), ("Form.Password", password));

    private Task<HttpResponseMessage> SignOutAsync(string html) =>
        client.PostAsync("/signout", new FormUrlEncodedContent([KeyValuePair.Create("__RequestVerificationToken", GetToken(html))]));

    private static async Task<string> ReadAsync(Task<HttpResponseMessage> response) =>
        await (await response).Content.ReadAsStringAsync();

    private static bool IsSignedIn(string html) => html.Contains("action=\"/signout\"");

    private static string GetToken(string html) =>
        Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;

    private async Task<T> ReadUserAsync<T>(Func<User, T> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return read(await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Users.SingleAsync());
    }

    private async Task ChangeUserAsync(Action<User> change)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        change(await db.Users.SingleAsync());
        await db.SaveChangesAsync();
    }
}
