using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;

namespace WikiNatin.IntegrationTests.Pages;

public class NeighborsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private long space;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        space = await app.CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Page_links_to_the_one_before_and_after_it()
    {
        await app.CreatePageAsync(space, "One");
        var two = await app.CreatePageAsync(space, "Two");
        await app.CreatePageAsync(space, "<b>Three");

        var html = await app.CreateClient().GetStringAsync($"/pages/{two}");

        Assert.Matches("rel=\"prev\" href=\"/pages/[0-9]+/one\".*One</span>", html);
        Assert.Matches("rel=\"next\" href=\"/pages/[0-9]+/b-three\".*&lt;b&gt;Three</span>", html);
    }

    [Fact]
    public async Task Only_page_has_none()
    {
        var only = await app.CreatePageAsync(space, "Only");

        Assert.DoesNotContain("class=\"neighbors\"", await app.CreateClient().GetStringAsync($"/pages/{only}"));
    }

    // Sections are skipped, and what is in them isn't a neighbor of what is around them.
    [Fact]
    public async Task Stays_in_the_same_section()
    {
        var first = await app.CreatePageAsync(space, "First");
        var section = await app.CreateSectionAsync(space, "Printers");
        var inside = await app.CreatePageAsync(space, "Inside", section);
        var last = await app.CreatePageAsync(space, "Last");

        Assert.Equal((null, "Last"), await GetAsync(first, app.AdminId));
        Assert.Equal((null, null), await GetAsync(inside, app.AdminId));
        Assert.Equal(("First", null), await GetAsync(last, app.AdminId));
    }

    [Fact]
    public async Task Follows_the_order_of_the_sidebar_and_not_of_making_them()
    {
        var one = await app.CreatePageAsync(space, "One");
        var two = await app.CreatePageAsync(space, "Two");
        var three = await app.CreatePageAsync(space, "Three");
        await ChangeAsync(one, node => node.Position = 99);

        Assert.Equal((null, "Three"), await GetAsync(two, app.AdminId));
        Assert.Equal(("Two", "One"), await GetAsync(three, app.AdminId));

        // With the same position, the id decides, as in the sidebar.
        foreach (var id in new[] { one, two, three })
        {
            await ChangeAsync(id, node => node.Position = 5);
        }

        Assert.Equal(("One", "Three"), await GetAsync(two, app.AdminId));
    }

    [Fact]
    public async Task Hidden_and_deleted_pages_are_skipped()
    {
        var one = await app.CreatePageAsync(space, "One");
        var secret = await app.CreatePageAsync(space, "Secret");
        var deleted = await app.CreatePageAsync(space, "Deleted");
        var last = await app.CreatePageAsync(space, "Last");
        await ChangeAsync(secret, node => node.IsPrivate = true);
        await ChangeAsync(deleted, node => node.DeletedAt = DateTimeOffset.UtcNow);
        var reader = await CreateReaderAsync();

        Assert.Equal((null, "Last"), await GetAsync(one, reader));
        Assert.Equal(("One", null), await GetAsync(last, reader));
        Assert.Equal((null, "Secret"), await GetAsync(one, app.AdminId));
    }

    private async Task<(string? Previous, string? Next)> GetAsync(long page, long user)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var neighbors = await scope.ServiceProvider.GetRequiredService<GetNeighborsHandler>()
            .HandleAsync(new GetNeighborsQuery(page, user), CancellationToken.None);
        return (neighbors.Previous?.Title, neighbors.Next?.Title);
    }

    private async Task ChangeAsync(long id, Action<Node> change)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        change(await db.Nodes.SingleAsync(node => node.Id == id));
        await db.SaveChangesAsync();
    }

    // Can view everything that isn't private.
    private async Task<long> CreateReaderAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var user = new User { Name = "Ana", Email = "ana@example.com", UserName = "ana@example.com" };
        var role = new Role { Name = "Readers", AllSpacesLevel = AccessLevel.View };
        db.AddRange(user, role);
        await db.SaveChangesAsync();
        db.UserRoles.Add(new() { UserId = user.Id, RoleId = role.Id });
        await db.SaveChangesAsync();
        return user.Id;
    }
}
