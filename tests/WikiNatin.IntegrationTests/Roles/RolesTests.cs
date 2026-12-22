using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Users;

namespace WikiNatin.IntegrationTests.Roles;

public class RolesTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long admin;
    private long self;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        admin = await ReadAsync(db => db.Roles.Select(role => role.Id).SingleAsync());
        self = await ReadAsync(db => db.Users.Select(user => user.Id).SingleAsync());
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Role_can_be_created_renamed_and_deleted_and_its_users_stay()
    {
        var it = await CreateRoleAsync(" IT <b> ");
        var ben = await CreateUserAsync("Ben", it);
        Assert.Contains("IT &lt;b&gt;", await client.GetStringAsync("/roles"));
        Assert.Contains("Ben", await client.GetStringAsync($"/roles/{it}"));

        await client.SubmitFormAsync($"/roles/edit/{it}", ("Form.Name", "Tech"), ("Form.Description", " Servers <b> "));
        Assert.Contains(">Tech</a>", await client.GetStringAsync("/roles"));
        Assert.Contains("<p class=\"page-note\">Servers &lt;b&gt;</p>", await client.GetStringAsync($"/roles/{it}"));
        Assert.Contains("value=\"Servers &lt;b&gt;\"", await client.GetStringAsync($"/roles/edit/{it}"));
        Assert.Contains("People: 1.", await client.GetStringAsync($"/roles/delete/{it}"));

        await client.SubmitFormAsync($"/roles/delete/{it}");
        Assert.DoesNotContain("Tech", await client.GetStringAsync("/roles"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/roles/{it}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/users/edit/{ben}")).StatusCode);
        Assert.Empty(await GetRolesAsync(ben));
    }

    [Theory]
    [InlineData("", "Enter a name.")]
    [InlineData("it", "Another role has this name.")]
    [InlineData("ADMIN", "Another role has this name.")]
    public async Task Bad_names_are_refused(string name, string error)
    {
        await CreateRoleAsync("IT");
        var hr = await CreateRoleAsync("HR");

        foreach (var address in new[] { "/roles/new", $"/roles/edit/{hr}" })
        {
            var response = await client.SubmitFormAsync(address, ("Form.Name", name));
            Assert.Contains(error, await response.Content.ReadAsStringAsync());
        }

        var tooLong = await client.SubmitFormAsync("/roles/new", ("Form.Name", new string('a', 101)));
        Assert.Contains("Use up to 100 characters.", await tooLong.Content.ReadAsStringAsync());
        tooLong = await client.SubmitFormAsync("/roles/new", ("Form.Name", "New"), ("Form.Description", new string('a', 201)));
        Assert.Contains("Use up to 200 characters.", await tooLong.Content.ReadAsStringAsync());
        Assert.Equal(3, await ReadAsync(db => db.Roles.CountAsync()));
    }

    [Fact]
    public async Task Search_finds_a_part_of_the_name_or_description()
    {
        await client.SubmitFormAsync("/roles/new", ("Form.Name", "Network team"), ("Form.Description", "Routers and Wi-Fi"));
        await client.SubmitFormAsync("/roles/new", ("Form.Name", "HR"));

        foreach (var words in new[] { "work", "ROUTER", "team wi-fi" })
        {
            var html = await client.GetStringAsync($"/roles?q={Uri.EscapeDataString(words)}");
            Assert.Contains(">Network team</a>", html);
            Assert.DoesNotContain(">HR</a>", html);
        }

        Assert.Contains("Nothing found.", await client.GetStringAsync("/roles?q=nothing"));
        Assert.Contains(">HR</a>", await client.GetStringAsync("/roles?q="));
    }

    [Fact]
    public async Task People_to_add_are_found_by_name_or_email()
    {
        var it = await CreateRoleAsync("IT");
        await CreateUserAsync("Dan-member", it);
        for (var number = 1; number <= 11; number++)
        {
            await app.CreateUserAsync($"Dan {number:00}");
        }

        await app.CreateUserAsync("Ella <b>");

        // Nobody is listed before searching.
        Assert.DoesNotContain("Dan 01", await client.GetStringAsync($"/roles/{it}"));

        var many = await client.GetStringAsync($"/roles/{it}?add=dan");
        Assert.Contains("aria-label=\"Add Dan 10\"", many);
        Assert.DoesNotContain("Dan 11", many);
        Assert.Contains("There are more.", many);
        Assert.DoesNotContain("aria-label=\"Add Dan-member\"", many);

        var one = await client.GetStringAsync($"/roles/{it}?add=ELLA");
        Assert.Contains("Ella &lt;b&gt;", one);
        Assert.DoesNotContain("There are more.", one);
        var ella = long.Parse(Regex.Match(one, "name=\"userId\" value=\"(\\d+)\">(?:(?!</form>).)*Ella", RegexOptions.Singleline).Groups[1].Value);
        await PostAsync(client, $"/roles/{it}?handler=AddMember", ("userId", $"{ella}"));
        Assert.Equal([it], await GetRolesAsync(ella));

        Assert.Contains("Nobody found.", await client.GetStringAsync($"/roles/{it}?add=ella"));
    }

    [Fact]
    public async Task Admin_role_stays_as_it_is()
    {
        await client.SubmitFormAsync("/roles/new", ("Form.Name", "IT"));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/roles/delete/{admin}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, $"/roles/delete/{admin}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync(client, $"/roles/edit/{admin}", ("Form.Name", "Boss"))).StatusCode);
        Assert.Contains(">Admin</a>", await client.GetStringAsync("/roles"));
    }

    [Fact]
    public async Task Roles_of_a_user_can_change_and_count_on_the_next_request()
    {
        var it = await CreateRoleAsync("IT");
        var hr = await CreateRoleAsync("HR");
        var cookie = await app.CreateUserAsync("Cora");
        var cora = await ReadAsync(db => db.Users.Where(user => user.Name == "Cora").Select(user => user.Id).SingleAsync());
        var browser = app.CreateSignedOutClient();
        browser.DefaultRequestHeaders.Add("Cookie", cookie);

        await SetRolesAsync(cora, it, admin);
        Assert.Equal([admin, it], await GetRolesAsync(cora));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/users")).StatusCode);
        Assert.Matches($"value=\"{it}\" checked", await client.GetStringAsync($"/users/edit/{cora}"));

        await SetRolesAsync(cora, hr);
        Assert.Equal([hr], await GetRolesAsync(cora));
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/users")).StatusCode);

        await SetRolesAsync(cora, 999);
        Assert.Empty(await GetRolesAsync(cora));
    }

    [Fact]
    public async Task Last_admin_keeps_the_role()
    {
        var response = await SetRolesAsync(self);

        Assert.Contains("This is the last Admin.", await response.Content.ReadAsStringAsync());
        Assert.Equal([admin], await GetRolesAsync(self));
        Assert.Equal("Test user", await ReadAsync(db => db.Users.Select(user => user.Name).SingleAsync()));

        // A disabled Admin doesn't count.
        var ben = await CreateUserAsync("Ben", admin);
        await PostAsync(client, $"/users/disable/{ben}", ("IsDisabled", "true"));
        Assert.Contains("This is the last Admin.", await (await SetRolesAsync(self)).Content.ReadAsStringAsync());

        await PostAsync(client, $"/users/disable/{ben}", ("IsDisabled", "false"));
        await SetRolesAsync(self);
        Assert.Empty(await GetRolesAsync(self));
    }

    [Fact]
    public async Task Admins_who_leave_at_the_same_moment_leave_one()
    {
        var ben = await CreateUserAsync("Ben", admin);

        var results = await Task.WhenAll(EditAsync(self), EditAsync(ben));

        Assert.Equal([EditUserResult.Saved, EditUserResult.LastAdmin], results.Order());
        Assert.Equal(1, await ReadAsync(db => db.UserRoles.CountAsync()));

        async Task<EditUserResult> EditAsync(long id)
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<EditUserHandler>()
                .HandleAsync(new EditUserCommand(id, "Changed", $"{id}@example.com", [], id), CancellationToken.None);
        }
    }

    [Fact]
    public async Task Others_cannot_open_or_change_roles()
    {
        var it = await CreateRoleAsync("IT");
        var other = app.CreateSignedOutClient();
        other.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));

        foreach (var address in new[] { "/roles", "/roles/new", $"/roles/{it}", $"/roles/edit/{it}", $"/roles/delete/{it}" })
        {
            Assert.Equal((address, HttpStatusCode.Forbidden), (address, (await other.GetAsync(address)).StatusCode));
            Assert.Equal((address, HttpStatusCode.Forbidden),
                (address, (await PostAsync(other, address, ("Form.Name", "Changed"))).StatusCode));
        }

        Assert.Contains(">IT</a>", await client.GetStringAsync("/roles"));
    }

    [Fact]
    public async Task Users_and_roles_are_in_settings_only_for_admin()
    {
        var other = app.CreateSignedOutClient();
        other.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));

        var home = await client.GetStringAsync("/");
        Assert.Contains("Settings</a>", home);
        Assert.DoesNotContain("href=\"/roles\"", home);
        Assert.DoesNotContain("Settings</a>", await other.GetStringAsync("/"));

        foreach (var address in new[] { "/users", "/users/new", "/roles", "/roles/new" })
        {
            var html = await client.GetStringAsync(address);
            var current = address.StartsWith("/users") ? "/users" : "/roles";
            Assert.Contains("href=\"/users\"", html);
            Assert.Contains("href=\"/roles\"", html);
            Assert.Matches($"class=\"tree-link\"[^>]*(aria-current=\"true\"[^>]*href=\"{current}\"|href=\"{current}\"[^>]*aria-current=\"true\")", html);
        }
    }

    [Fact]
    public async Task Missing_roles_and_requests_without_a_token_are_refused()
    {
        foreach (var address in new[] { "/roles/edit/999", "/roles/delete/999" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(address)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, address, ("Form.Name", "IT"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsync("/roles/new", new FormUrlEncodedContent([]))).StatusCode);
    }

    private async Task<long> CreateRoleAsync(string name)
    {
        await client.SubmitFormAsync("/roles/new", ("Form.Name", name));
        return await ReadAsync(db => db.Roles.Where(role => role.Name == name.Trim()).Select(role => role.Id).SingleAsync());
    }

    private async Task<long> CreateUserAsync(string name, long role)
    {
        await client.SubmitFormAsync(
            "/users/new", ("Form.Name", name), ("Form.Email", $"{name}@example.com"), ("RoleIds", $"{role}"));
        return await ReadAsync(db => db.Users.Where(user => user.Name == name).Select(user => user.Id).SingleAsync());
    }

    private async Task<HttpResponseMessage> SetRolesAsync(long user, params long[] roles)
    {
        var name = await ReadAsync(db => db.Users.Where(item => item.Id == user).Select(item => item.Name).SingleAsync());
        return await client.SubmitFormAsync($"/users/edit/{user}",
            [("Form.Name", name), ("Form.Email", $"{user}@example.com"), .. roles.Select(role => ("RoleIds", $"{role}"))]);
    }

    private Task<List<long>> GetRolesAsync(long user) => ReadAsync(db => db.UserRoles
        .Where(member => member.UserId == user).Select(member => member.RoleId).Order().ToListAsync());

    // With the token of a page everyone can open.
    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string address, params (string Name, string Value)[] fields)
    {
        var token = Regex.Match(await browser.GetStringAsync("/password"),
            "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        return await browser.PostAsync(address, new FormUrlEncodedContent(
            fields.Append(("__RequestVerificationToken", token)).Select(field => KeyValuePair.Create(field.Item1, field.Item2))));
    }

    private async Task<TResult> ReadAsync<TResult>(Func<WikiDbContext, Task<TResult>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
