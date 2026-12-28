using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Users;

namespace WikiNatin.IntegrationTests.Accounts;

public class WindowsLoginTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Ben = @"EXAMPLE\ben";
    private const string Cora = @"EXAMPLE\cora";
    private const string Password = "correct horse battery";

    private TestApp app = null!;
    private long ben;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync(hasWindowsLogin: true);
        ben = await CreateAsync("Ben", Ben);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Windows_account_opens_the_page_someone_wanted()
    {
        var browser = OpenBrowser(Ben);
        Assert.Contains("Sign in with your Windows account", await browser.GetStringAsync("/signin?returnUrl=/account"));

        var response = await browser.GetAsync("/signin/windows?returnUrl=/account");

        Assert.Equal("/account", response.Headers.Location!.OriginalString);
        var account = await browser.GetStringAsync("/account");
        Assert.Contains("ben@example.com", account);
        Assert.DoesNotContain("Form.CurrentPassword", account);
        Assert.Equal("/", (await browser.GetAsync("/signin/windows?returnUrl=https://evil.example.org")).Headers.Location!.OriginalString);
    }

    // IIS says who everyone at the company is. That alone must not open anything.
    [Fact]
    public async Task Windows_account_alone_is_not_signed_in()
    {
        foreach (var name in FakeWindows.Accounts.Keys)
        {
            var response = await OpenBrowser(name).GetAsync("/spaces");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("/signin", response.Headers.Location!.PathAndQuery);
        }
    }

    [Fact]
    public async Task Account_that_no_user_has_stays_out()
    {
        var browser = OpenBrowser(@"EXAMPLE\eve<b>");

        var html = await browser.GetStringAsync("/signin/windows");

        Assert.Contains(@"EXAMPLE\eve&lt;b&gt; can", html);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Disabled_user_stays_out()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DisableUserHandler>()
                .HandleAsync(new DisableUserCommand(ben, IsDisabled: true, app.AdminId), CancellationToken.None);
        }

        Assert.Equal(HttpStatusCode.OK, (await OpenBrowser(Ben).GetAsync("/signin/windows")).StatusCode);
    }

    // The browser asks for a password then, and shows the page after Cancel.
    [Fact]
    public async Task Computer_without_an_account_is_asked_and_can_use_a_password()
    {
        var response = await OpenBrowser(null).GetAsync("/signin/windows");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Negotiate", response.Headers.WwwAuthenticate.ToString());
        Assert.Contains("href=\"/signin\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Next_time_goes_by_itself_but_not_after_signing_out()
    {
        var browser = OpenBrowser(Ben);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/signin")).StatusCode);
        await browser.GetAsync("/signin/windows");

        var signedOut = OpenBrowser(Ben);
        signedOut.DefaultRequestHeaders.Add("Cookie", "wikinatin-windows=1");
        var again = await signedOut.GetAsync("/signin?returnUrl=/account");
        Assert.Equal("/signin/windows?ReturnUrl=%2Faccount", again.Headers.Location!.OriginalString);

        var token = Regex.Match(await browser.GetStringAsync("/account"), "__RequestVerificationToken\"[^>]* value=\"([^\"]+)");
        await browser.PostAsync(
            "/signout", new FormUrlEncodedContent([KeyValuePair.Create("__RequestVerificationToken", token.Groups[1].Value)]));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/signin")).StatusCode);
    }

    [Fact]
    public async Task Password_stops_working_except_for_admin()
    {
        var cora = await CreateAsync("Cora", Cora);
        foreach (var id in new[] { ben, cora })
        {
            await using var scope = app.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await users.FindByIdAsync($"{id}"))!;
            await users.RemovePasswordAsync(user);
            await users.AddPasswordAsync(user, Password);
            user.MustChangePassword = false;
            await users.UpdateAsync(user);
            if (id == cora)
            {
                await users.AddToRoleAsync(user, Role.Admin);
            }
        }

        await OpenBrowser(Ben).GetAsync("/signin/windows");
        await OpenBrowser(Cora).GetAsync("/signin/windows");

        Assert.Equal(HttpStatusCode.OK, (await UsePasswordAsync("ben@example.com")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await UsePasswordAsync("cora@example.com")).StatusCode);
    }

    [Fact]
    public async Task Admin_fills_in_the_account()
    {
        var admin = app.CreateClient();
        Assert.Contains("name=\"Form.WindowsAccount\"", await admin.GetStringAsync("/users/new"));

        var unknown = await SaveAsync(admin, ben, "EXAMPLE\\nobody");
        Assert.Contains("know this account", await unknown.Content.ReadAsStringAsync());
        var cora = await CreateAsync("Cora", Cora);
        var taken = await SaveAsync(admin, cora, "example\\BEN");
        Assert.Contains("Another user has this Windows account.", await taken.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await OpenBrowser(Cora).GetAsync("/signin/windows")).StatusCode);

        // Another account ends the sessions of the old one.
        var browser = OpenBrowser(Ben);
        await browser.GetAsync("/signin/windows");
        await SaveAsync(admin, cora, "");
        await SaveAsync(admin, ben, "example\\CORA");

        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/account")).StatusCode);
        Assert.Contains("can", await OpenBrowser(Ben).GetStringAsync("/signin/windows"));
        Assert.Equal(HttpStatusCode.Redirect, (await OpenBrowser(Cora).GetAsync("/signin/windows")).StatusCode);
        Assert.Contains(@"value=""EXAMPLE\cora""", await admin.GetStringAsync($"/users/edit/{ben}")); // As Windows writes it.
        await using var scope = app.Services.CreateAsyncScope();
        var details = await scope.ServiceProvider.GetRequiredService<WikiDbContext>().AuditEntries.Select(entry => entry.Details).ToListAsync();
        Assert.Contains(@"Windows account: EXAMPLE\ben → EXAMPLE\cora", details);
    }

    // Otherwise they could give an Admin their own Windows account, and come in as that Admin.
    [Fact]
    public async Task Someone_who_manages_users_cannot_take_over_an_admin()
    {
        var cookie = await app.CreateUserAsync("Mia", isAdmin: false);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var mia = await db.Users.Where(user => user.Name == "Mia").Select(user => user.Id).SingleAsync();
        var role = new Role { Name = "Helpdesk", CanManageUsers = true };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        db.UserRoles.Add(new IdentityUserRole<long> { UserId = mia, RoleId = role.Id });
        await db.SaveChangesAsync();
        var admin = await db.UserRoles.Where(member => member.UserId == app.AdminId).Select(member => member.RoleId).ToListAsync();

        var result = await scope.ServiceProvider.GetRequiredService<EditUserHandler>().HandleAsync(
            new EditUserCommand(app.AdminId, "Test user", "test@example.com", admin, mia, WindowsAccount: Cora), CancellationToken.None);

        Assert.NotNull(cookie);
        Assert.Equal(EditUserResult.Refused, result);
        Assert.Equal(HttpStatusCode.OK, (await OpenBrowser(Cora).GetAsync("/signin/windows")).StatusCode);
    }

    [Fact]
    public async Task Without_the_setting_there_is_only_the_password()
    {
        await using var usual = await postgres.StartAppAsync();
        var client = usual.CreateSignedOutClient(followsRedirects: false);

        Assert.DoesNotContain("/signin/windows", await client.GetStringAsync("/signin"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/signin/windows")).StatusCode);
        Assert.DoesNotContain("WindowsAccount", await usual.CreateClient().GetStringAsync("/users/new"));
    }

    [Fact]
    public void Company_login_and_windows_login_together_stop_the_app()
    {
        using var both = new TestApp(company: new FakeCompany(), hasWindowsLogin: true);

        var error = Assert.Throws<InvalidOperationException>(() => both.CreateClient());

        Assert.Contains("not both", error.Message);
    }

    // Null is a computer that isn't in the company.
    private HttpClient OpenBrowser(string? account)
    {
        var client = app.CreateSignedOutClient(followsRedirects: false);
        if (account is not null)
        {
            client.DefaultRequestHeaders.Add(FakeWindows.Header, account);
        }

        return client;
    }

    private Task<HttpResponseMessage> UsePasswordAsync(string email) =>
        OpenBrowser(null).SubmitFormAsync("/signin", ("Form.Email", email), ("Form.Password", Password));

    private async Task<HttpResponseMessage> SaveAsync(HttpClient admin, long id, string account)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Users.SingleAsync(user => user.Id == id);
        return await admin.SubmitFormAsync(
            $"/users/edit/{id}", ("Form.Name", user.Name), ("Form.Email", user.Email!), ("Form.WindowsAccount", account));
    }

    private async Task<long> CreateAsync(string name, string account)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<CreateUserHandler>().HandleAsync(
            new CreateUserCommand(name, $"{name.ToLowerInvariant()}@example.com", [], app.AdminId, account), CancellationToken.None);
        return result.User!.Id;
    }
}
