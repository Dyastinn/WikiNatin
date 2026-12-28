using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;
using WikiNatin.Web.Features.Users;

namespace WikiNatin.IntegrationTests.Accounts;

public class CompanyLoginTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Address = "https://wiki.example.com";
    private const string Email = "ben@example.com";
    private const string Password = "correct horse battery";

    private readonly FakeCompany company = new();
    private TestApp app = null!;
    private long ben;

    // The cookie of the last browser that signed in.
    private string? lastCookie;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync(publicAddress: Address, company: company);
        ben = await CreateAsync("Ben", Email);
        company.Person["sub"] = "ben-1";
        company.Person["email"] = Email;
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Company_account_opens_the_page_someone_wanted()
    {
        var space = await app.CreateSpaceAsync("Network");
        await GiveSpacesAsync(ben);
        var browser = OpenBrowser();
        var signIn = await browser.GetStringAsync($"/signin?returnUrl=/spaces/{space}");
        Assert.Contains("Sign in with Example Co", signIn);

        var link = WebUtility.HtmlDecode(Regex.Match(signIn, "href=\"(/signin/company[^\"]*)").Groups[1].Value);
        var end = await SignInAsync(browser, link);

        Assert.Equal($"/spaces/{space}", end.Headers.Location!.OriginalString);
        Assert.Contains("Network", await (await browser.GetAsync("/spaces")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Company_gets_the_exact_address_and_no_secret()
    {
        var asked = (await OpenBrowser().GetAsync("/signin/company")).Headers.Location!;

        var query = QueryHelpers.ParseQuery(asked.Query);
        Assert.StartsWith($"{FakeCompany.Authority}/authorize?", asked.OriginalString);
        Assert.Equal($"{Address}/signin-oidc", query["redirect_uri"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("openid email profile", query["scope"]);
        Assert.DoesNotContain("secret", asked.OriginalString);
    }

    // Someone who leaves loses the company account. A password would still work.
    [Fact]
    public async Task Password_stops_working_and_the_page_of_the_account_says_so()
    {
        await SetPasswordAsync(ben);
        Assert.True(await CanUsePasswordAsync(Email));
        var browser = OpenBrowser();

        await SignInAsync(browser);

        Assert.False(await CanUsePasswordAsync(Email));
        var account = await browser.GetStringAsync("/account");
        Assert.Contains("you have no password here", account);
        Assert.DoesNotContain("Form.CurrentPassword", account);
    }

    // For when the company login doesn't work.
    [Fact]
    public async Task Admin_keeps_the_password()
    {
        await GiveAdminAsync(ben);
        await SetPasswordAsync(ben);

        Assert.Equal("/", (await SignInAsync(OpenBrowser())).Headers.Location!.OriginalString);

        Assert.True(await CanUsePasswordAsync(Email));
    }

    [Fact]
    public async Task Temporary_password_is_not_needed()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CreateUserHandler>()
                .HandleAsync(new CreateUserCommand("Cora", "cora@example.com", [], app.AdminId), CancellationToken.None);
        }

        company.Person["sub"] = "cora-1";
        company.Person["email"] = "Cora@Example.com";
        var browser = OpenBrowser();

        await SignInAsync(browser);

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Someone_an_admin_did_not_add_stays_out_and_gets_no_account()
    {
        company.Person["sub"] = "eve-1";
        company.Person["email"] = "eve<b>@example.com";
        var browser = OpenBrowser();

        var end = await SignInAsync(browser);

        Assert.Contains("eve&lt;b&gt;@example.com can", await end.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).StatusCode);
        Assert.Equal(2, await CountAsync(db => db.Users)); // The Admin of the test, and Ben.
    }

    [Fact]
    public async Task Disabled_user_stays_out()
    {
        Assert.NotNull((await SignInAsync(OpenBrowser())).Headers.Location);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DisableUserHandler>()
                .HandleAsync(new DisableUserCommand(ben, IsDisabled: true, app.AdminId), CancellationToken.None);
        }

        Assert.Null((await SignInAsync(OpenBrowser())).Headers.Location);
    }

    // The id counts after the first time, not the email.
    [Fact]
    public async Task New_colleague_with_the_same_email_does_not_get_the_old_account()
    {
        await SignInAsync(OpenBrowser());
        company.Person["email"] = "ben.new@example.com";
        Assert.NotNull((await SignInAsync(OpenBrowser())).Headers.Location);

        company.Person["sub"] = "ben-2";
        company.Person["email"] = Email;

        Assert.Null((await SignInAsync(OpenBrowser())).Headers.Location);
    }

    [Fact]
    public async Task After_disconnecting_the_next_account_with_the_email_is_connected()
    {
        var browser = OpenBrowser();
        await SignInAsync(browser);
        var admin = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Address) });
        Assert.Contains("Signs in with a company account", await admin.GetStringAsync($"/users/edit/{ben}"));

        var token = Regex.Match(await admin.GetStringAsync($"/users/edit/{ben}"), "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"");
        var answer = await admin.PostAsync(
            $"/users/disconnect/{ben}", new FormUrlEncodedContent([KeyValuePair.Create("__RequestVerificationToken", token.Groups[1].Value)]));

        Assert.Contains("The company account is disconnected.", await answer.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).StatusCode); // Signed out.
        company.Person["sub"] = "ben-2";
        Assert.NotNull((await SignInAsync(OpenBrowser())).Headers.Location);
        Assert.Equal(2, await CountAsync(db => db.AuditEntries.Where(entry => entry.Action == AuditAction.CompanyLoginConnected)));
        Assert.Equal(1, await CountAsync(db => db.AuditEntries.Where(entry => entry.Action == AuditAction.CompanyLoginDisconnected)));
    }

    [Fact]
    public async Task Only_admin_disconnects_someone_who_manages_users()
    {
        await GiveAdminAsync(ben);
        await SignInAsync(OpenBrowser());
        var manager = await CreateAsync("Mia", "mia@example.com");
        await using var scope = app.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<DisconnectUserHandler>()
            .HandleAsync(new DisconnectUserCommand(ben, manager), CancellationToken.None);

        Assert.Equal(DisconnectUserResult.Refused, result);
    }

    // Every sign-in is asked again after 12 hours, however busy someone is.
    [Fact]
    public async Task Sign_in_ends_after_half_a_day()
    {
        var browser = OpenBrowser();
        await SignInAsync(browser);

        // With a sliding time, the cookie would be sent again halfway.
        await using var scope = app.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var ticket = options.TicketDataFormat.Unprotect(lastCookie)!;

        Assert.False(ticket.Properties.AllowRefresh);
        Assert.False(ticket.Properties.IsPersistent);
        Assert.InRange(ticket.Properties.ExpiresUtc!.Value - DateTimeOffset.UtcNow, TimeSpan.FromHours(11), TimeSpan.FromHours(12));
    }

    [Theory]
    [InlineData("key")]
    [InlineData("audience")]
    [InlineData("browser")]
    [InlineData("twice")]
    public async Task Answer_that_is_not_right_is_refused(string wrong)
    {
        company.HasWrongKey = wrong == "key";
        company.Audience = wrong == "audience" ? "another app" : FakeCompany.ClientId;
        var browser = OpenBrowser();
        var back = company.SignIn((await browser.GetAsync("/signin/company")).Headers.Location!);
        if (wrong == "twice")
        {
            await browser.GetAsync(back);
        }

        // With "browser", someone else gets a link to sign in as the attacker.
        var response = await (wrong is "browser" or "twice" ? OpenBrowser() : browser).GetAsync(back);

        Assert.Equal("/signin/company?handler=Failed", response.Headers.Location!.OriginalString);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(cookie => cookie.StartsWith("wikinatin-sign-in=") || Regex.IsMatch(cookie, "^Identity.External=.+?;(?!.*1970)")));
    }

    [Fact]
    public async Task Cancel_and_a_company_that_is_down_say_so()
    {
        var browser = OpenBrowser();
        var state = QueryHelpers.ParseQuery((await browser.GetAsync("/signin/company")).Headers.Location!.Query)["state"];
        var cancelled = await browser.GetAsync(QueryHelpers.AddQueryString(
            "/signin-oidc", new Dictionary<string, string?> { ["error"] = "access_denied", ["state"] = state }));
        Assert.Contains("work. Try again.", await browser.GetStringAsync(cancelled.Headers.Location));

        await using var other = await postgres.StartAppAsync(publicAddress: Address, company: new FakeCompany { IsDown = true });
        var client = other.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Address), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Remove("Cookie");
        Assert.Contains("work. Try again.", await client.GetStringAsync("/signin/company"));
    }

    [Fact]
    public async Task Link_to_another_site_goes_home_instead()
    {
        var end = await SignInAsync(OpenBrowser(), "/signin/company?returnUrl=https://evil.example.org");

        Assert.Equal("/", end.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Without_the_setting_there_is_only_the_password()
    {
        await using var usual = await postgres.StartAppAsync();
        var client = usual.CreateSignedOutClient(followsRedirects: false);

        Assert.DoesNotContain("/signin/company", await client.GetStringAsync("/signin"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/signin/company")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/signin/company?handler=Done")).StatusCode);
    }

    [Theory]
    [InlineData("https://login.microsoftonline.com/common/v2.0", "x", "tenant id")]
    [InlineData("http://login.example.com", "x", "https://")]
    [InlineData("https://login.example.com", "", "OIDC_CLIENT_SECRET")]
    public void Wrong_settings_stop_the_app_and_say_why(string authority, string secret, string expected)
    {
        using var wrong = new TestApp(publicAddress: Address).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("CompanyLogin:Authority", authority);
            builder.UseSetting("CompanyLogin:ClientId", "wiki");
            builder.UseSetting("CompanyLogin:ClientSecret", secret);
        });

        var error = Assert.Throws<OptionsValidationException>(() => wrong.CreateClient());

        Assert.Contains(expected, error.Message);
    }

    [Theory]
    [InlineData("https://login.example.com", null, null, true)]
    [InlineData("https://login.example.com", "true", null, true)]
    [InlineData("https://login.example.com", "False", null, false)]
    [InlineData("https://accounts.google.com", "true", null, false)] // A private account with the email of the company.
    [InlineData("https://accounts.google.com", "true", "example.com", true)]
    public void Only_an_email_that_the_company_vouches_for_counts(string authority, string? isVerified, string? domain, bool counts)
    {
        var claims = new List<Claim> { new("sub", "1"), new("email", Email) };
        if (isVerified is not null)
        {
            claims.Add(new Claim("email_verified", isVerified));
        }

        if (domain is not null)
        {
            claims.Add(new Claim("hd", domain));
        }

        Assert.Equal(counts, CompanyAccount.Read(new ClaimsPrincipal(new ClaimsIdentity(claims)), authority) is not null);
    }

    // The company of a guest can fill in any email, also one of a colleague here.
    [Theory]
    [InlineData(null, true)]
    [InlineData("https://login.microsoftonline.com/our-tenant/v2.0", true)]
    [InlineData("https://sts.windows.net/another-tenant/", false)]
    [InlineData("live.com", false)]
    public void Guest_in_microsoft_does_not_count(string? idp, bool counts)
    {
        var claims = new List<Claim> { new("sub", "1"), new("email", Email), new("tid", "our-tenant") };
        if (idp is not null)
        {
            claims.Add(new Claim("idp", idp));
        }

        var account = CompanyAccount.Read(
            new ClaimsPrincipal(new ClaimsIdentity(claims)), "https://login.microsoftonline.com/our-tenant/v2.0");

        Assert.Equal(counts, account is not null);
    }

    private HttpClient OpenBrowser()
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Address), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Remove("Cookie");
        return client;
    }

    // Goes to the company and back. Returns the last answer: a redirect into the wiki, or the page that says no.
    private async Task<HttpResponseMessage> SignInAsync(HttpClient browser, string start = "/signin/company")
    {
        var asked = (await browser.GetAsync(start)).Headers.Location!;
        var back = await browser.GetAsync(company.SignIn(asked));
        var end = await browser.GetAsync(back.Headers.Location);
        if (end.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            lastCookie = cookies.Select(cookie => Regex.Match(cookie, "^wikinatin-sign-in=([^;]+)").Groups[1].Value).FirstOrDefault(value => value != "");
        }

        return end;
    }

    private async Task<bool> CanUsePasswordAsync(string email)
    {
        var response = await OpenBrowser().SubmitFormAsync("/signin", ("Form.Email", email), ("Form.Password", Password));
        return response.StatusCode == HttpStatusCode.Redirect;
    }

    private async Task<long> CreateAsync(string name, string email)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var user = new User { Name = name, Email = email, UserName = email };
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(user)).Succeeded);
        return user.Id;
    }

    private async Task SetPasswordAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.True((await users.AddPasswordAsync((await users.FindByIdAsync($"{id}"))!, Password)).Succeeded);
    }

    private async Task GiveAdminAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync($"{id}"))!, Role.Admin)).Succeeded);
    }

    private async Task GiveSpacesAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var role = new Role { Name = "Readers", AllSpacesLevel = AccessLevel.View };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        db.UserRoles.Add(new IdentityUserRole<long> { UserId = id, RoleId = role.Id });
        await db.SaveChangesAsync();
    }

    private async Task<int> CountAsync<T>(Func<WikiDbContext, IQueryable<T>> find)
        where T : class
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await find(scope.ServiceProvider.GetRequiredService<WikiDbContext>()).CountAsync();
    }
}
