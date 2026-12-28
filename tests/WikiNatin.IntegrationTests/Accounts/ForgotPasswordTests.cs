using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests.Accounts;

public class ForgotPasswordTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Address = "https://wiki.example.com";
    private const string Email = "ben@example.com";
    private const string OldPassword = "correct horse battery";
    private const string NewPassword = "another good password";

    private readonly FakeMailServer mail = new();
    private TestApp app = null!;
    private HttpClient client = null!;
    private long ben;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync(publicAddress: Address, mailPort: mail.Port);
        client = CreateBrowser();
        ben = await AddUserAsync("Ben", Email);
    }

    public async Task DisposeAsync()
    {
        await app.DisposeAsync();
        await mail.DisposeAsync();
    }

    [Fact]
    public async Task Link_in_the_email_gives_a_new_password_once()
    {
        var elsewhere = CreateBrowser();
        await SignInAsync(elsewhere, OldPassword);
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await SignInAsync(client, "not my password"); // Locks the account.
        }

        Assert.Contains("href=\"/forgot-password\"", await client.GetStringAsync("/signin"));
        var link = await AskAsync(" BEN@example.com ");
        var message = Assert.Single(mail.Received);
        Assert.Equal(Email, Assert.Single(message.To.Mailboxes).Address);
        Assert.Equal("wiki@example.com", Assert.Single(message.From.Mailboxes).Address);
        Assert.StartsWith($"{Address}/reset-password?user={ben}&code=", link);
        Assert.Contains("Hello Ben,", message.TextBody);

        // Mail programs open links too, so that alone changes nothing.
        var page = await client.GetAsync(link);
        Assert.True(page.Headers.CacheControl!.NoStore);
        Assert.Contains("Choose a new password", await page.Content.ReadAsStringAsync());

        var saved = await ChooseAsync(link, NewPassword);

        Assert.Equal("/signin", saved.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Password changed", await saved.Content.ReadAsStringAsync());
        Assert.Equal("/signin", await GetPathAsync(elsewhere, "/"));
        Assert.Equal("/signin", await SignInAsync(CreateBrowser(), OldPassword));
        Assert.Equal("/", await SignInAsync(CreateBrowser(), NewPassword));
        Assert.Contains("work anymore", Decode(await client.GetStringAsync(link)));
        var entry = await ReadAsync(db => db.AuditEntries.SingleAsync());
        Assert.Equal((AuditAction.PasswordReset, "Ben", "Ben"), (entry.Action, entry.Subject, entry.ActorName));
    }

    [Fact]
    public async Task Nobody_can_find_out_which_emails_have_an_account()
    {
        await AddUserAsync("Dan", "dan@example.com");
        await ReadAsync(db => db.Users.Where(user => user.Name == "Dan")
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.DisabledAt, DateTimeOffset.UtcNow)));

        var unknown = await (await SubmitAsync("nobody@example.com")).ReadWithoutTokenAsync();
        var disabled = await (await SubmitAsync("dan@example.com")).ReadWithoutTokenAsync();
        var known = await (await SubmitAsync(Email)).ReadWithoutTokenAsync();

        Assert.Contains("If this email has an account", known);
        Assert.Equal(known, unknown);
        Assert.Equal(known, disabled);

        // They are sent in order, so the others would be here too.
        await mail.WaitForAsync(1);
        Assert.Equal(Email, Assert.Single(Assert.Single(mail.Received).To.Mailboxes).Address);
    }

    [Fact]
    public async Task Link_never_leads_to_the_address_of_the_request()
    {
        var token = await client.AddTokenAsync("/forgot-password", [("Form.Email", Email)]);
        client.DefaultRequestHeaders.Host = "evil.example.org";
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "evil.example.org");

        await client.PostAsync("/forgot-password", new FormUrlEncodedContent(token));

        var message = await mail.WaitForAsync(1);
        Assert.DoesNotContain("evil", message.TextBody);
        Assert.Contains($"{Address}/reset-password", message.TextBody);
    }

    [Fact]
    public async Task One_address_can_ask_and_choose_twenty_times()
    {
        for (var attempt = 1; attempt <= 20; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await SubmitAsync($"user{attempt}@example.com")).StatusCode);
        }

        var asked = await SubmitAsync(Email);

        Assert.Equal(HttpStatusCode.TooManyRequests, asked.StatusCode);
        Assert.Contains("Too many tries. Wait 5 minutes", await asked.Content.ReadAsStringAsync());

        app.Visitor = IPAddress.Parse("10.200.0.1");
        var link = await AskAsync(Email);
        for (var attempt = 1; attempt <= 20; attempt++)
        {
            await ChooseAsync(link, "short");
        }

        var chosen = await ChooseAsync(link, NewPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, chosen.StatusCode);
        Assert.Contains("Too many tries. Wait 5 minutes", await chosen.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Someone_gets_three_emails_in_an_hour_and_each_link_works()
    {
        await AddUserAsync("Cora", "cora@example.com");
        for (var time = 1; time <= 5; time++)
        {
            await SubmitAsync(Email);
        }

        await SubmitAsync("cora@example.com");

        Assert.Equal("cora@example.com", Assert.Single((await mail.WaitForAsync(4)).To.Mailboxes).Address);
        Assert.Equal(4, mail.Received.Count);
        await ChooseAsync(FindLink(mail.Received.First().TextBody), NewPassword);
        Assert.Equal("/", await SignInAsync(CreateBrowser(), NewPassword));

        // A new password also ends the other links.
        Assert.Contains("work anymore", Decode(await client.GetStringAsync(FindLink(mail.Received.ElementAt(1).TextBody))));
    }

    [Theory]
    [InlineData("code")]
    [InlineData("user")]
    [InlineData("nothing")]
    [InlineData("email")]
    [InlineData("disabled")]
    [InlineData("time")]
    public async Task Link_that_is_changed_or_too_old_is_refused(string reason)
    {
        var admin = app.AdminId;
        var link = await AskAsync(Email);
        var form = await client.AddTokenAsync("/forgot-password",
            [("Form.NewPassword", NewPassword), ("Form.RepeatPassword", NewPassword)]);
        switch (reason)
        {
            case "code":
                link = link[..^10] + (link[^10] == 'A' ? 'B' : 'A') + link[^9..];
                break;

            case "user":
                link = link.Replace($"user={ben}", $"user={admin}");
                break;

            case "nothing":
                link = $"{Address}/reset-password";
                break;

            case "email":
                await ReadAsync(db => db.Users.Where(user => user.Id == ben).ExecuteUpdateAsync(set => set
                    .SetProperty(user => user.Email, "new@example.com").SetProperty(user => user.NormalizedEmail, "NEW@EXAMPLE.COM")));
                break;

            case "disabled":
                await ReadAsync(db => db.Users.Where(user => user.Id == ben)
                    .ExecuteUpdateAsync(set => set.SetProperty(user => user.DisabledAt, DateTimeOffset.UtcNow)));
                break;

            case "time":
                var lifespan = app.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
                Assert.Equal(TimeSpan.FromHours(1), lifespan.TokenLifespan);
                lifespan.TokenLifespan = TimeSpan.Zero;
                break;
        }

        var before = await ReadAsync(db => db.Users.OrderBy(user => user.Id).Select(user => user.PasswordHash).ToListAsync());

        Assert.Contains("work anymore", Decode(await client.GetStringAsync(link)));
        var refused = await client.PostAsync(link, new FormUrlEncodedContent(form));

        Assert.Contains("work anymore", Decode(await refused.Content.ReadAsStringAsync()));
        Assert.Equal(before, await ReadAsync(db => db.Users.OrderBy(user => user.Id).Select(user => user.PasswordHash).ToListAsync()));
    }

    [Fact]
    public async Task Bad_password_is_refused_and_the_link_still_works()
    {
        var link = await AskAsync(Email);
        foreach (var (password, repeat, error) in new[]
        {
            ("short", "short", "Use 12 to 128 characters."),
            (NewPassword, "something else", "The passwords are not the same."),
            ("123456qwerty", "123456qwerty", "easy to guess"),
            (Email, Email, "easy to guess"),
        })
        {
            Assert.Contains(error, await (await ChooseAsync(link, password, repeat)).Content.ReadAsStringAsync());
        }

        Assert.Equal("/", await SignInAsync(CreateBrowser(), OldPassword));
        await ChooseAsync(link, NewPassword);
        Assert.Equal("/", await SignInAsync(CreateBrowser(), NewPassword));
    }

    [Fact]
    public async Task Bad_email_is_refused()
    {
        foreach (var (email, error) in new[]
        {
            ("", "Enter an email."), ("ben", "Enter a valid email."), ($"{new string('a', 200)}@example.com", "Use up to 200 characters."),
            ("a\0b@example.com", "can't be saved"),
        })
        {
            var refused = await client.SubmitMultipartFormAsync("/forgot-password", ("Form.Email", email));
            Assert.Contains(error, Decode(await refused.Content.ReadAsStringAsync()));
        }
    }

    [Fact]
    public async Task Without_email_the_page_says_to_ask_an_admin()
    {
        await using var without = await postgres.StartAppAsync();
        var browser = without.CreateSignedOutClient();

        var html = await browser.GetStringAsync("/forgot-password");

        Assert.Contains("Ask an Admin", html);
        Assert.DoesNotContain("Form.Email", html);
        var output = new StringWriter();
        Assert.Equal(1, await ServerCommands.RunAsync(without.Services, ["test-email", Email], output));
        Assert.Contains("Set SMTP_HOST", output.ToString());
    }

    [Fact]
    public async Task Command_on_the_server_sends_a_test()
    {
        var output = new StringWriter();

        Assert.Equal(0, await ServerCommands.RunAsync(app.Services, ["test-email", "ana@example.com"], output));

        Assert.Contains("Sent.", output.ToString());
        Assert.Equal("ana@example.com", Assert.Single(Assert.Single(mail.Received).To.Mailboxes).Address);
        Assert.Equal(1, await ServerCommands.RunAsync(app.Services, ["test-email"], output));
    }

    // The next person still gets theirs, and the log has no address in it.
    [Fact]
    public async Task Mail_server_that_refuses_is_in_the_log_without_the_address()
    {
        await using var refusing = new FakeMailServer("550 unknown");
        await using var broken = await postgres.StartAppAsync(publicAddress: Address, mailPort: refusing.Port);
        await AddUserAsync("Ben", Email, broken);
        var browser = CreateBrowser(broken);

        for (var time = 1; time <= 2; time++)
        {
            var answer = await browser.SubmitFormAsync("/forgot-password", ("Form.Email", Email));
            Assert.Contains("If this email has an account", await answer.Content.ReadAsStringAsync());
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (broken.Errors.Count < 2)
        {
            await Task.Delay(20, limit.Token);
        }

        Assert.All(broken.Errors, error => Assert.Contains("Could not send a link", error));
        Assert.All(broken.Errors, error => Assert.DoesNotContain("ben@", error, StringComparison.OrdinalIgnoreCase));
        var output = new StringWriter();
        Assert.Equal(1, await ServerCommands.RunAsync(broken.Services, ["test-email", Email], output));
        Assert.Contains("Could not send it", output.ToString());
    }

    [Fact]
    public async Task Nothing_is_sent_without_encryption_unless_chosen()
    {
        var settings = new MailSettings { Host = "127.0.0.1", Port = mail.Port, From = "wiki@example.com" };

        await Assert.ThrowsAnyAsync<NotSupportedException>(() =>
            new MailSender(Options.Create(settings)).SendAsync(Email, "Hi", "Hi", CancellationToken.None));

        Assert.Empty(mail.Received);
    }

    [Theory]
    [InlineData(null, "wiki@example.com", null, "PUBLIC_ADDRESS")]
    [InlineData(Address, "", null, "MAIL_FROM")]
    [InlineData(Address, "wiki@example.com", "secret", "SMTP_SECURITY")]
    public void Wrong_settings_stop_the_app_and_say_why(string? address, string from, string? password, string error)
    {
        using var wrong = new TestApp(publicAddress: address, mailPort: 25).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Mail:From", from);
            builder.UseSetting("Mail:Password", password);
        });

        var stopped = Assert.Throws<OptionsValidationException>(() => wrong.CreateClient());

        Assert.Contains(error, stopped.Message);
    }

    // With HTTPS, because the cookies are only for that when there is a public address.
    private HttpClient CreateBrowser(TestApp? other = null)
    {
        var browser = (other ?? app).CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(Address) });
        browser.DefaultRequestHeaders.Remove("Cookie");
        return browser;
    }

    private async Task<long> AddUserAsync(string name, string email, TestApp? other = null)
    {
        await using var scope = (other ?? app).Services.CreateAsyncScope();
        var user = new User { Name = name, Email = email, UserName = email };
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(user, OldPassword)).Succeeded);
        return user.Id;
    }

    private Task<HttpResponseMessage> SubmitAsync(string email) =>
        client.SubmitFormAsync("/forgot-password", ("Form.Email", email));

    private async Task<string> AskAsync(string email)
    {
        await SubmitAsync(email);
        return FindLink((await mail.WaitForAsync(1)).TextBody);
    }

    private static string FindLink(string? text) => Regex.Match(text!, "https://\\S+").Value;

    private Task<HttpResponseMessage> ChooseAsync(string link, string password, string? repeat = null) =>
        client.SubmitFormAsync(link, ("Form.NewPassword", password), ("Form.RepeatPassword", repeat ?? password));

    private static async Task<string> SignInAsync(HttpClient browser, string password) =>
        (await browser.SubmitFormAsync("/signin", ("Form.Email", Email), ("Form.Password", password)))
            .RequestMessage!.RequestUri!.AbsolutePath;

    private static async Task<string> GetPathAsync(HttpClient browser, string address) =>
        (await browser.GetAsync(address)).RequestMessage!.RequestUri!.AbsolutePath;

    private static string Decode(string html) => WebUtility.HtmlDecode(html).Replace('’', '\'');

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
