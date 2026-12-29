using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.IntegrationTests.App;

public class NewVersionTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Badge = "<span class=\"badge\">New version</span>";

    [Fact]
    public async Task Only_an_Admin_sees_that_a_new_version_is_out()
    {
        await using var app = await postgres.StartAppAsync(isNew: true);
        var admin = app.CreateClient();
        var manager = app.CreateSignedOutClient();
        manager.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Mara", canManageUsers: true));
        Assert.DoesNotContain(Badge, await admin.GetStringAsync("/users"));

        app.Services.GetRequiredService<NewVersion>().Number = "99.0.0";

        Assert.Contains(Badge, await admin.GetStringAsync("/users"));
        Assert.Contains("<span class=\"badge\">99.0.0</span>", await admin.GetStringAsync("/settings/about"));
        var aboutOfManager = await manager.GetStringAsync("/settings/about");
        Assert.Contains(AppVersion.Text, aboutOfManager);
        Assert.DoesNotContain("New version", aboutOfManager);
        Assert.DoesNotContain("99.0.0", aboutOfManager);
    }

    [Fact]
    public async Task Never_contacts_GitHub_when_it_is_turned_off()
    {
        await using var app = await postgres.StartAppAsync();
        await using var scope = app.Services.CreateAsyncScope();

        Assert.Null(scope.ServiceProvider.GetService<UpdateCheck>());
    }
}
