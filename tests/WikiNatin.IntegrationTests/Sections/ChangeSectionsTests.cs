using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.IntegrationTests.Sections;

// Renaming and deleting sections.
public class ChangeSectionsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long space;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        space = await app.CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Renamed_section_shows_its_new_name_and_keeps_its_content()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var page = await app.CreatePageAsync(space, "Reset", wifi);
        Assert.Contains("value=\"Wi-Fi\"", await client.GetStringAsync($"/sections/rename/{wifi}"));

        var response = await client.SubmitFormAsync($"/sections/rename/{wifi}", ("Form.Name", " Wireless "));

        var section = await response.Content.ReadAsStringAsync();
        Assert.Contains(">Wireless</h1>", section);
        Assert.Contains("Reset</a>", section);
        Assert.Contains(">Wireless</a>", await client.GetStringAsync($"/pages/{page}"));
    }

    [Fact]
    public async Task Bad_names_are_refused_and_the_old_name_stays()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var address = $"/sections/rename/{wifi}";

        var empty = await client.SubmitFormAsync(address, ("Form.Name", " "));
        var tooLong = await client.SubmitFormAsync(address, ("Form.Name", new string('a', 201)));
        var tampered = await client.SubmitMultipartFormAsync(address, ("Form.Name", "a\0b"));

        Assert.Contains("Enter a name.", await empty.Content.ReadAsStringAsync());
        Assert.Contains("up to 200 characters", await tooLong.Content.ReadAsStringAsync());
        Assert.Contains("This text has a character", await tampered.Content.ReadAsStringAsync());
        Assert.Contains(">Wi-Fi</h1>", await client.GetStringAsync($"/sections/{wifi}"));
    }

    [Fact]
    public async Task Delete_asks_first_and_counts_every_level_below()
    {
        var wifi = await app.CreateSectionAsync(space, "<b>Wi-Fi</b>");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        var guests = await app.CreateSectionAsync(space, "Guests", zones);
        await app.CreatePageAsync(space, "One", wifi);
        await app.CreatePageAsync(space, "Two", zones);
        await app.CreatePageAsync(space, "Three", guests);
        await app.CreatePageAsync(space, "Outside");
        var deleted = await app.CreatePageAsync(space, "Already deleted", guests);
        await client.SubmitFormAsync($"/pages/delete/{deleted}");

        var question = WebUtility.HtmlDecode(await client.GetStringAsync($"/sections/delete/{wifi}"));
        var raw = await client.GetStringAsync($"/sections/delete/{wifi}");

        Assert.Contains("Pages: 3 · Sections: 2", question);
        Assert.Contains("&lt;b&gt;Wi-Fi&lt;/b&gt;", raw);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/sections/{wifi}")).StatusCode);
        Assert.Contains("Nothing is inside.", await client.GetStringAsync(
            $"/sections/delete/{await app.CreateSectionAsync(space, "New")}"));
    }

    [Fact]
    public async Task Delete_names_everything_inside_in_the_order_of_the_tree()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        await app.CreatePageAsync(space, "<i>Last</i>", wifi);
        await app.CreatePageAsync(space, "Guests", await app.CreateSectionAsync(space, "Lobby", zones));
        await app.CreatePageAsync(space, "Outside");
        await client.SubmitFormAsync($"/pages/delete/{await app.CreatePageAsync(space, "Already deleted", zones)}");

        var html = await client.GetStringAsync($"/sections/delete/{wifi}");
        var list = html[html.IndexOf("inside-list", StringComparison.Ordinal)..html.IndexOf("</form>", html.IndexOf("inside-list", StringComparison.Ordinal), StringComparison.Ordinal)];

        int[] places = [.. new[] { ">Zones<", ">Lobby<", ">Guests<", "&lt;i&gt;Last&lt;/i&gt;" }
            .Select(name => list.IndexOf(name, StringComparison.Ordinal))];
        Assert.DoesNotContain(-1, places);
        Assert.Equal(places.Order(), places);
        Assert.DoesNotContain("Outside", list);
        Assert.DoesNotContain("Already deleted", list);
    }

    [Fact]
    public async Task Delete_of_a_big_section_says_how_many_more_there_are()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
            db.Nodes.AddRange(Enumerable.Range(1, ListInsideHandler.MaxItems + 3).Select(number =>
                new Node { SpaceId = space, ParentId = wifi, Title = $"Page {number}", Position = number }));
            await db.SaveChangesAsync();
        }

        var html = await client.GetStringAsync($"/sections/delete/{wifi}");

        Assert.Contains(">Page 200<", html);
        Assert.DoesNotContain(">Page 201<", html);
        Assert.Contains("And 3 more.", html);
    }

    [Fact]
    public async Task Deleting_a_section_deletes_everything_inside_and_nothing_else()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        var guests = await app.CreateSectionAsync(space, "Guests", zones);
        var deep = await app.CreatePageAsync(space, "Deep", guests);
        var sibling = await app.CreatePageAsync(space, "Sibling", wifi);
        var other = await app.CreatePageAsync(space, "Other", await app.CreateSectionAsync(space, "Cables"));

        var response = await client.SubmitFormAsync($"/sections/delete/{zones}");

        Assert.Equal($"/sections/{wifi}", response.RequestMessage!.RequestUri!.AbsolutePath);
        foreach (var address in new[]
        {
            $"/sections/{zones}", $"/sections/{guests}", $"/pages/{deep}", $"/sections/tree/{guests}",
            $"/sections/rename/{zones}", $"/sections/delete/{zones}", $"/pages/new/{space}?section={guests}",
        })
        {
            Assert.Equal((address, HttpStatusCode.NotFound), (address, (await client.GetAsync(address)).StatusCode));
        }

        foreach (var address in new[] { $"/pages/{sibling}", $"/pages/{other}" })
        {
            Assert.Equal((address, HttpStatusCode.OK), (address, (await client.GetAsync(address)).StatusCode));
        }

        var top = await client.SubmitFormAsync($"/sections/delete/{wifi}");
        Assert.Equal($"/spaces/{space}", top.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Page_deleted_earlier_keeps_its_own_time()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var page = await app.CreatePageAsync(space, "Reset", wifi);
        await client.SubmitFormAsync($"/pages/delete/{page}");
        var before = await GetDeletedAtAsync(page);

        await client.SubmitFormAsync($"/sections/delete/{wifi}");

        Assert.NotNull(before);
        Assert.Equal(before, await GetDeletedAtAsync(page));
        Assert.NotNull(await GetDeletedAtAsync(wifi));
    }

    [Fact]
    public async Task Pages_and_missing_or_deleted_sections_are_refused()
    {
        var page = await app.CreatePageAsync(space, "Reset");
        var gone = await app.CreateSectionAsync(space, "Gone");
        await client.SubmitFormAsync($"/sections/delete/{gone}");

        await using var scope = app.Services.CreateAsyncScope();
        var rename = scope.ServiceProvider.GetRequiredService<RenameSectionHandler>();
        var delete = scope.ServiceProvider.GetRequiredService<DeleteSectionHandler>();
        Assert.False(await rename.HandleAsync(new RenameSectionCommand(page, "Changed", app.AdminId), CancellationToken.None));
        Assert.Null(await delete.HandleAsync(new DeleteSectionCommand(page, app.AdminId), CancellationToken.None));
        foreach (var id in new[] { gone, 999 })
        {
            await Assert.ThrowsAsync<NoAccessException>(
                () => rename.HandleAsync(new RenameSectionCommand(id, "Changed", app.AdminId), CancellationToken.None));
            await Assert.ThrowsAsync<NoAccessException>(
                () => delete.HandleAsync(new DeleteSectionCommand(id, app.AdminId), CancellationToken.None));
        }

        Assert.Contains(">Reset</h1>", await client.GetStringAsync($"/pages/{page}"));
    }

    [Theory]
    [InlineData("rename")]
    [InlineData("delete")]
    public async Task Post_without_antiforgery_token_is_refused(string action)
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var form = new FormUrlEncodedContent([KeyValuePair.Create("Form.Name", "Changed")]);

        var response = await client.PostAsync($"/sections/{action}/{wifi}", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(">Wi-Fi</h1>", await client.GetStringAsync($"/sections/{wifi}"));
    }

    [Fact]
    public async Task Page_being_added_while_its_section_is_deleted_is_deleted_too()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        await using var adding = await db.Database.BeginTransactionAsync();
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<HoldPlaceHandler>()
            .HandleAsync(new HoldPlaceCommand(space, zones), CancellationToken.None));
        var page = new Node { SpaceId = space, ParentId = zones, Title = "Late" };
        db.Nodes.Add(page);
        await db.SaveChangesAsync();

        var deleting = DeleteSectionAsync(wifi);
        await app.AssertIsWaitingAsync(deleting);
        await adding.CommitAsync();

        Assert.NotNull(await deleting);
        Assert.NotNull(await GetDeletedAtAsync(page.Id));
    }

    [Fact]
    public async Task Page_saved_while_its_section_is_being_deleted_is_refused()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        await using var deleting = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM spaces WHERE id = {space} FOR UPDATE");
        await db.Database.ExecuteSqlAsync($"UPDATE nodes SET deleted_at = now() WHERE id = {wifi}");

        var saving = SavePageAsync(wifi);
        await app.AssertIsWaitingAsync(saving);
        await deleting.CommitAsync();

        Assert.Equal(CreatePageStatus.PlaceNotFound, (await saving).Status);
    }

    private async Task<DeletedSection?> DeleteSectionAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DeleteSectionHandler>()
            .HandleAsync(new DeleteSectionCommand(id, app.AdminId), CancellationToken.None);
    }

    private async Task<CreatePageResult> SavePageAsync(long section)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreatePageHandler>()
            .HandleAsync(new CreatePageCommand(space, "Late", "<p>Hi</p>", app.AdminId, section), CancellationToken.None);
    }

    private async Task<DateTimeOffset?> GetDeletedAtAsync(long id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Nodes
            .IgnoreQueryFilters().Where(node => node.Id == id).Select(node => node.DeletedAt).SingleAsync();
    }
}
