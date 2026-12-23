using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Audit;

// Cora has the role IT.
//
//   Network
//     Wi-Fi      section
//       Reset    page
//     Zones      section
public class AuditTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;
    private long zones;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        role = await ReadAsync(async db =>
        {
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            var user = await db.Users.SingleAsync(user => user.Name == "Cora");
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = added.Id });
            await db.SaveChangesAsync();
            return added.Id;
        });
        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        reset = await app.CreatePageAsync(space, "Reset", wifi);
        zones = await app.CreateSectionAsync(space, "Zones");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Access_says_what_changed_for_which_role()
    {
        await SetAccessAsync(admin, $"space={space}", "None", "View");
        await SetAccessAsync(admin, $"item={wifi}", "None", "Edit");
        await PostAsync(admin, $"/access?item={wifi}&handler=Set", ("isPrivate", "true"), ("wasPrivate", "false"));
        await SetAccessAsync(admin, $"space={space}", "View", "None");
        await SetAccessAsync(admin, $"space={space}", "None", "None"); // Changes nothing.

        Assert.Equal(
            [
                (AuditAction.AccessChanged, "Network", "IT: None → View"),
                (AuditAction.AccessChanged, "Network › Wi-Fi", "IT: None → Edit"),
                (AuditAction.AccessChanged, "Network › Wi-Fi", "Limited: no → yes"),
                (AuditAction.AccessChanged, "Network", "IT: View → None"),
            ],
            await GetEntriesAsync());
    }

    [Fact]
    public async Task Role_that_keeps_access_by_itself_is_recorded_too()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Manage);

        await PostAsync(cora, $"/access?item={wifi}&handler=Set", ("isPrivate", "true"), ("wasPrivate", "false"));

        Assert.Equal(
            (AuditAction.AccessChanged, "Network › Wi-Fi", "IT: None → Manage, Limited: no → yes"), (await GetEntriesAsync())[^1]);
    }

    [Fact]
    public async Task Access_of_a_role_says_every_difference()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SetRoleAccessHandler>().HandleAsync(
                new SetRoleAccessCommand(
                    app.AdminId, role, AccessLevel.View, [new LevelChoice { Id = space, Level = AccessLevel.Edit }], true, false),
                CancellationToken.None);
        }

        Assert.Equal(
            [(AuditAction.RoleAccessChanged, "IT", "All spaces: None → View, Create spaces: no → yes, Network: None → Edit")],
            await GetEntriesAsync());
    }

    [Fact]
    public async Task Moves_and_deletes_are_recorded_with_their_place()
    {
        await admin.SubmitFormAsync($"/sections/move/{reset}?to={zones}");
        await PostAsync(admin, $"/comments/new/{reset}", ("Form.Text", "Secret words"));
        var comment = await ReadAsync(db => db.Comments.Select(comment => comment.Id).SingleAsync());
        await admin.SubmitFormAsync($"/comments/delete/{comment}");
        await admin.UploadAsync($"/pages/attach/{reset}", "plan.txt", "The plan"u8.ToArray());
        var file = await ReadAsync(db => db.Files.Select(file => file.Id).SingleAsync());
        await admin.SubmitFormAsync($"/pages/files/delete/{reset}/{file}");
        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        await admin.SubmitFormAsync($"/sections/delete/{wifi}");
        await admin.SubmitFormAsync($"/spaces/delete/{space}");

        var admins = await ReadAsync(db => db.Users.Where(user => user.Id == app.AdminId).Select(user => user.Name).SingleAsync());
        Assert.Equal(
            [
                (AuditAction.ItemMoved, "Reset", "Network › Wi-Fi → Network › Zones"),
                (AuditAction.CommentDeleted, "Network › Reset", $"By {admins}"),
                (AuditAction.FileDeleted, "Network › Reset", "plan.txt"),
                (AuditAction.PageDeleted, "Network › Reset", ""),
                (AuditAction.SectionDeleted, "Network › Wi-Fi", "Sections and pages: 1"),
                (AuditAction.SpaceDeleted, "Network", ""),
            ],
            await GetEntriesAsync());
        Assert.DoesNotContain("Secret words", await admin.GetStringAsync("/settings/audit"));
    }

    [Fact]
    public async Task Changes_to_people_and_roles_are_recorded_without_emails_and_passwords()
    {
        await admin.SubmitFormAsync("/roles/new", ("Form.Name", "HR"));
        var hr = await ReadAsync(db => db.Roles.Where(role => role.Name == "HR").Select(role => role.Id).SingleAsync());
        await admin.SubmitFormAsync("/users/new", ("Form.Name", "Ben"), ("Form.Email", "ben@example.com"), ("RoleIds", $"{hr}"));
        var ben = await ReadAsync(db => db.Users.Where(user => user.Name == "Ben").Select(user => user.Id).SingleAsync());
        await admin.SubmitFormAsync(
            $"/users/edit/{ben}", ("Form.Name", "Benjie"), ("Form.Email", "benjie@example.com"), ("RoleIds", $"{role}"));
        await PostAsync(admin, $"/users/disable/{ben}", ("IsDisabled", "true"));
        await PostAsync(admin, $"/users/disable/{ben}", ("IsDisabled", "false"));
        var password = await (await PostAsync(admin, $"/users/reset-password/{ben}")).Content.ReadAsStringAsync();
        await admin.SubmitFormAsync($"/roles/edit/{hr}", ("Form.Name", "People"));
        await admin.SubmitFormAsync($"/roles/delete/{hr}");

        Assert.Equal(
            [
                (AuditAction.RoleCreated, "HR", ""),
                (AuditAction.UserCreated, "Ben", ""),
                (AuditAction.UserRolesChanged, "Ben", "Added: HR"),
                (AuditAction.UserChanged, "Benjie", "Name: Ben → Benjie, Email changed"),
                (AuditAction.UserRolesChanged, "Benjie", "Removed: HR, Added: IT"),
                (AuditAction.UserDisabled, "Benjie", ""),
                (AuditAction.UserEnabled, "Benjie", ""),
                (AuditAction.PasswordReset, "Benjie", ""),
                (AuditAction.RoleChanged, "People", "Name: HR → People"),
                (AuditAction.RoleDeleted, "People", "People: 0"),
            ],
            await GetEntriesAsync());
        var log = await admin.GetStringAsync("/settings/audit?size=all");
        Assert.DoesNotContain("@example.com", log);
        Assert.DoesNotContain(Regex.Match(password, "<code>([^<]+)</code>").Groups[1].Value, log);
    }

    [Fact]
    public async Task Settings_and_exports_are_recorded()
    {
        await admin.SubmitFormAsync(
            "/settings/files", ("Form.MaxMegabytes", "2"), ("Form.MaxFiles", "5"), ("Form.Types", "pdf txt"));
        var version = Regex.Match(
            await admin.GetStringAsync("/settings/search"), "name=\"Version\" value=\"([0-9A-F]+)\"").Groups[1].Value;
        await admin.SubmitFormAsync("/settings/search", ("Form.Groups", "hindi di"), ("Version", version));
        await admin.SubmitFormAsync($"/templates/new/{reset}", ("Form.Name", "How-to"));
        var template = await ReadAsync(db => db.PageTemplates.Select(template => template.Id).SingleAsync());
        await PostAsync(admin, $"/settings/templates?id={template}");
        await admin.GetStringAsync($"/export?item={wifi}"); // Only the question.
        await admin.GetAsync($"/export?item={wifi}&format=markdown");
        await admin.GetStringAsync("/search?q=my%20secret");
        await admin.GetStringAsync("/settings/searches?handler=Export");
        await PostAsync(admin, "/settings/searches", ("Words", "my secret"));
        await admin.GetStringAsync("/settings/audit?handler=Export");

        Assert.Equal(
            [
                (AuditAction.UploadLimitsChanged, "", "2 MB, 5 files on a page, pdf txt"),
                (AuditAction.WordListChanged, "", "Lines: 1"),
                (AuditAction.TemplateSaved, "How-to", "From Reset"),
                (AuditAction.TemplateDeleted, "How-to", ""),
                (AuditAction.PagesExported, "Network › Wi-Fi", "Markdown"),
                (AuditAction.SearchesExported, "", ""),
                (AuditAction.SearchesDeleted, "", "Times searched: 1"),
                (AuditAction.AuditExported, "", ""),
            ],
            await GetEntriesAsync());
    }

    [Fact]
    public async Task Refused_changes_leave_nothing()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        var before = await GetEntriesAsync();

        await PostAsync(cora, $"/pages/delete/{reset}");
        await PostAsync(cora, $"/spaces/delete/{space}");
        await SetAccessAsync(cora, $"item={wifi}", "None", "Manage");
        await PostAsync(cora, "/roles/new", ("Form.Name", "Mine"));
        await PostAsync(admin, "/roles/new", ("Form.Name", "admin")); // The name is taken.
        await PostAsync(admin, $"/users/disable/{app.AdminId}", ("IsDisabled", "true"));

        Assert.Equal(before, await GetEntriesAsync());
    }

    [Fact]
    public async Task Without_an_entry_nothing_is_changed()
    {
        await ReadAsync(db => db.Database.ExecuteSqlAsync($"ALTER TABLE audit_entries RENAME TO away"));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var delete = scope.ServiceProvider.GetRequiredService<DeletePageHandler>();
            await Assert.ThrowsAnyAsync<Exception>(
                () => delete.HandleAsync(new DeletePageCommand(reset, app.AdminId), CancellationToken.None));
        }

        Assert.True(await ReadAsync(db => db.Nodes.AnyAsync(node => node.Id == reset)));
    }

    [Fact]
    public async Task Log_names_who_and_keeps_old_names()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Manage);
        var page = await app.CreatePageAsync(space, "<b>Bold</b>");
        await PostAsync(cora, $"/pages/delete/{page}");
        await ReadAsync(db => db.Users.Where(user => user.Name == "Cora")
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.Name, "Corazon")));

        var log = WebUtility.HtmlDecode(await admin.GetStringAsync("/settings/audit"));

        Assert.Contains("<td>Cora</td>", log);
        Assert.DoesNotContain("Corazon", log);
        Assert.Contains("&lt;b&gt;Bold", await admin.GetStringAsync("/settings/audit"));
        Assert.Contains("Page deleted", log);
    }

    [Fact]
    public async Task Only_an_admin_sees_exports_and_sets_the_log()
    {
        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        var manager = app.CreateSignedOutClient();
        manager.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Mia", allSpaces: AccessLevel.Manage));
        var signedOut = app.CreateSignedOutClient();

        foreach (var address in new[] { "/settings/audit", "/settings/audit?handler=Export" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync(address)).StatusCode);
            Assert.DoesNotContain("Reset", await (await signedOut.GetAsync(address)).Content.ReadAsStringAsync());
        }

        Assert.Equal(
            HttpStatusCode.Forbidden, (await PostAsync(manager, "/settings/audit?handler=Keep", ("years", "1"))).StatusCode);
        Assert.DoesNotContain("/settings/audit", await manager.GetStringAsync("/"));
        Assert.Equal(2, await ReadAsync(db => db.AuditSettings.Select(settings => settings.KeepYears).SingleAsync()));
    }

    [Fact]
    public async Task Old_entries_are_deleted_after_the_years_an_admin_chose()
    {
        var now = DateTimeOffset.UtcNow;
        await AddAsync((now.AddYears(-2).AddDays(-1), "Too old"), (now.AddYears(-2).AddDays(1), "Almost"), (now.AddMonths(-6), "New"));

        // Hidden before anything deletes it.
        Assert.DoesNotContain("Too old", await admin.GetStringAsync("/settings/audit"));
        Assert.Contains("Almost", await admin.GetStringAsync("/settings/audit"));

        await PostAsync(admin, "/settings/audit?handler=Keep", ("years", "5"));
        Assert.Equal(3, (await GetEntriesAsync()).Count(entry => entry.Action == AuditAction.PageDeleted));

        await PostAsync(admin, "/settings/audit?handler=Keep", ("years", "1"));
        Assert.Equal(
            [
                (AuditAction.PageDeleted, "New", ""),
                (AuditAction.AuditSettingsChanged, "", "Years: 2 → 5"),
                (AuditAction.AuditSettingsChanged, "", "Years: 5 → 1"),
            ],
            await GetEntriesAsync());
        Assert.Matches("value=\"1\" selected", await admin.GetStringAsync("/settings/audit"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("4")]
    [InlineData("x")]
    public async Task Other_years_are_refused(string years)
    {
        Assert.Equal(
            HttpStatusCode.BadRequest, (await PostAsync(admin, "/settings/audit?handler=Keep", ("years", years))).StatusCode);

        Assert.Equal(2, await ReadAsync(db => db.AuditSettings.Select(settings => settings.KeepYears).SingleAsync()));
        Assert.Empty(await GetEntriesAsync());
    }

    [Fact]
    public async Task Log_can_be_filtered_searched_and_exported()
    {
        await admin.SubmitFormAsync("/roles/new", ("Form.Name", "=1+1"));
        await admin.SubmitFormAsync($"/pages/delete/{reset}");

        Assert.Equal(["Page deleted", "Role created"], await ListAsync(""));
        Assert.Equal(["Page deleted"], await ListAsync("?show=deleted"));
        Assert.Equal(["Role created"], await ListAsync("?show=people"));
        Assert.Empty(await ListAsync("?show=exports"));
        Assert.Equal(["Page deleted"], await ListAsync("?q=network%20reset"));

        var export = await admin.GetAsync("/settings/audit?handler=Export");
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        var csv = Encoding.UTF8.GetString(await export.Content.ReadAsByteArrayAsync());
        Assert.Contains("\"Page deleted\",\"Network › Reset\",\"\"", csv);
        Assert.Contains("\"Role created\",\"'=1+1\",\"\"", csv);
    }

    [Fact]
    public void Every_action_has_a_text_and_a_filter()
    {
        var text = app.Services.GetRequiredService<IStringLocalizer>();

        Assert.All(Enum.GetNames<AuditAction>(), name => Assert.False(text[$"Audit.{name}"].ResourceNotFound, name));
        Assert.Empty(Enum.GetValues<AuditAction>().Except(AuditGroups.All.Values.SelectMany(actions => actions)));
    }

    private Task<HttpResponseMessage> SetAccessAsync(HttpClient browser, string place, string before, string level) =>
        PostAsync(browser, $"/access?{place}&handler=Set",
            ("Roles[0].Id", $"{role}"), ("Roles[0].Before", before), ("Roles[0].Level", level));

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string address, params (string Name, string Value)[] fields) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/account", fields)));

    private Task<int> AddAsync(params (DateTimeOffset At, string Subject)[] entries) => ReadAsync(db =>
    {
        db.AuditEntries.AddRange(entries.Select(entry => new AuditEntry
        {
            At = entry.At,
            ActorName = "Someone",
            Action = AuditAction.PageDeleted,
            Subject = entry.Subject,
            Details = "",
        }));
        return db.SaveChangesAsync();
    });

    private async Task<List<string>> ListAsync(string query) =>
        [.. Regex.Matches(await admin.GetStringAsync("/settings/audit" + query), "class=\"table-name\">([^<]*)<")
            .Select(match => match.Groups[1].Value)];

    // The oldest first.
    private async Task<List<(AuditAction Action, string Subject, string Details)>> GetEntriesAsync() =>
        [.. (await ReadAsync(db => db.AuditEntries.OrderBy(entry => entry.Id).ToListAsync()))
            .Select(entry => (entry.Action, entry.Subject, entry.Details))];

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
