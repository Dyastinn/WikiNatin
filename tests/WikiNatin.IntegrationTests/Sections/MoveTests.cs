using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.IntegrationTests.Sections;

public class MoveTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long space;

    // Wi-Fi (Zones (Guests (Deep)), Reset), Cables, About
    private long wifi;
    private long zones;
    private long guests;
    private long deep;
    private long reset;
    private long cables;
    private long about;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        zones = await app.CreateSectionAsync(space, "Zones", wifi);
        guests = await app.CreateSectionAsync(space, "Guests", zones);
        deep = await app.CreatePageAsync(space, "Deep", guests);
        reset = await app.CreatePageAsync(space, "Reset", wifi);
        cables = await app.CreateSectionAsync(space, "Cables");
        about = await app.CreatePageAsync(space, "About");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Page_moves_to_the_end_of_the_chosen_section()
    {
        var response = await client.SubmitFormAsync($"/sections/move/{about}?to={wifi}&arrange=true");

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal($"/spaces/{space}?arrange=true", response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("Moved", html);
        Assert.Equal(["Wi-Fi", "Cables"], GetRows(html));
        Assert.Equal(["Zones", "Reset", "About"], GetRows(await client.GetStringAsync($"/sections/{wifi}")));
        Assert.Equal(["Network", "Wi-Fi"], GetPath(await client.GetStringAsync($"/pages/{about}")));
    }

    [Fact]
    public async Task Section_moves_with_everything_in_it()
    {
        var response = await client.SubmitFormAsync($"/sections/move/{zones}?to={cables}");

        // Not opened from the list, so it goes to the section itself, in its new place.
        Assert.Equal($"/sections/{zones}", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal(["Network", "Cables"], GetPath(await response.Content.ReadAsStringAsync()));
        Assert.Equal(["Reset"], GetRows(await client.GetStringAsync($"/sections/{wifi}")));
        Assert.Equal(["Network", "Cables", "Zones", "Guests"], GetPath(await client.GetStringAsync($"/pages/{deep}")));
    }

    [Fact]
    public async Task Item_moves_to_the_top_level()
    {
        await client.SubmitFormAsync($"/sections/move/{guests}");

        Assert.Equal(["Wi-Fi", "Cables", "About", "Guests"], GetRows(await client.GetStringAsync($"/spaces/{space}")));
        Assert.Equal(["Network", "Guests"], GetPath(await client.GetStringAsync($"/pages/{deep}")));
    }

    [Fact]
    public async Task Places_that_are_not_allowed_are_refused_and_nothing_changes()
    {
        var gone = await app.CreateSectionAsync(space, "Gone");
        await client.SubmitFormAsync($"/sections/delete/{gone}");

        // Itself, its child, its grandchild, a page, deleted, missing.
        foreach (var place in new[] { wifi, zones, guests, about, gone, 999 })
        {
            Assert.Equal((place, MoveItemResult.PlaceNotAllowed), (place, await MoveAsync(wifi, place)));
            Assert.Equal((place, HttpStatusCode.NotFound),
                (place, (await client.GetAsync($"/sections/move/{wifi}?to={place}")).StatusCode));
        }

        Assert.Equal(["Wi-Fi", "Cables", "About"], GetRows(await client.GetStringAsync($"/spaces/{space}")));
        Assert.Equal(["Network", "Wi-Fi", "Zones", "Guests"], GetPath(await client.GetStringAsync($"/pages/{deep}")));
    }

    [Fact]
    public async Task Place_that_was_just_deleted_asks_for_another_one()
    {
        var token = await GetTokenAsync($"/sections/move/{about}?to={cables}");
        await client.SubmitFormAsync($"/sections/delete/{cables}");

        var response = await PostAsync(about, cables, token);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Choose another one.", html);
        Assert.Contains($"action=\"/sections/move/{about}\"", html);
    }

    [Fact]
    public async Task Two_sections_moved_into_each_other_at_the_same_moment_both_stay()
    {
        for (var round = 0; round < 5; round++)
        {
            var one = await app.CreateSectionAsync(space, "One");
            var two = await app.CreateSectionAsync(space, "Two");

            var results = await Task.WhenAll(MoveAsync(one, two), MoveAsync(two, one));

            Assert.Equal([MoveItemResult.Moved, MoveItemResult.PlaceNotAllowed], results.Order());
        }
    }

    [Fact]
    public async Task Item_that_is_already_there_keeps_its_place()
    {
        var html = await client.GetStringAsync($"/sections/move/{wifi}");

        Assert.Contains("Already here", html);
        Assert.Matches("<button[^>]* disabled", html);
        Assert.DoesNotContain("Already here", await client.GetStringAsync($"/sections/move/{wifi}?to={cables}"));
        Assert.Equal(MoveItemResult.AlreadyThere, await MoveAsync(wifi, null));
        Assert.Equal(["Wi-Fi", "Cables", "About"], GetRows(await client.GetStringAsync($"/spaces/{space}")));
    }

    [Fact]
    public async Task Choosing_a_place_shows_only_sections_and_not_the_item_itself()
    {
        Assert.Equal(["Cables"], GetPlaces(await client.GetStringAsync($"/sections/move/{wifi}")));
        Assert.Equal(["Wi-Fi", "Cables"], GetPlaces(await client.GetStringAsync($"/sections/move/{about}")));

        var inside = await client.GetStringAsync($"/sections/move/{about}?to={zones}");
        Assert.Equal(["Guests"], GetPlaces(inside));
        Assert.Equal(["Spaces", "Network", "Wi-Fi", "Zones"], GetPath(inside));
        Assert.Contains("No sections inside", await client.GetStringAsync($"/sections/move/{about}?to={guests}"));
    }

    [Fact]
    public async Task Long_list_of_places_is_split_and_stays_in_the_section()
    {
        for (var number = 1; number <= PagedList.PageSize + 1; number++)
        {
            await app.CreateSectionAsync(space, $"Rack {number}", cables);
        }

        Assert.Contains($"?p=2&amp;to={cables}\"", await client.GetStringAsync($"/sections/move/{about}?to={cables}"));
        Assert.Equal(["Rack 51"], GetPlaces(await client.GetStringAsync($"/sections/move/{about}?p=2&to={cables}")));
    }

    [Fact]
    public async Task Names_are_shown_as_text()
    {
        var section = await app.CreateSectionAsync(space, "<script>alert(1)</script>");

        foreach (var address in new[] { $"{about}", $"{about}?to={section}", $"{section}" })
        {
            Assert.DoesNotContain("<script>alert", await client.GetStringAsync($"/sections/move/{address}"));
        }
    }

    [Fact]
    public async Task Missing_items_and_wrong_requests_are_refused()
    {
        var token = await GetTokenAsync($"/sections/move/{about}");
        await client.SubmitFormAsync($"/pages/delete/{reset}");

        foreach (var id in new[] { reset, 999 })
        {
            await Assert.ThrowsAsync<NoAccessException>(() => MoveAsync(id, cables));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/sections/move/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(id, cables, token)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/sections/move/{about}?to=abc")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(about, "abc", token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(about, cables, "")).StatusCode);
        Assert.Equal(["Wi-Fi", "Cables", "About"], GetRows(await client.GetStringAsync($"/spaces/{space}")));
    }

    [Fact]
    public async Task Moving_into_a_section_that_is_being_deleted_is_refused()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        await using var deleting = await db.Database.BeginTransactionAsync();
        await db.LockTreeAsync(space, CancellationToken.None);
        await db.Database.ExecuteSqlAsync($"UPDATE nodes SET deleted_at = now() WHERE id = {cables}");

        var moving = MoveAsync(about, cables);
        Assert.NotSame(moving, await Task.WhenAny(moving, Task.Delay(500)));
        await deleting.CommitAsync();

        Assert.Equal(MoveItemResult.PlaceNotAllowed, await moving);
    }

    private async Task<MoveItemResult> MoveAsync(long id, long? section)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MoveItemHandler>()
            .HandleAsync(new MoveItemCommand(id, section, app.AdminId), CancellationToken.None);
    }

    private Task<HttpResponseMessage> PostAsync(long id, object place, string token) =>
        client.PostAsync($"/sections/move/{id}", new FormUrlEncodedContent(
            [KeyValuePair.Create("to", $"{place}"), KeyValuePair.Create("__RequestVerificationToken", token)]));

    private async Task<string> GetTokenAsync(string address) => Regex.Match(
        await client.GetStringAsync(address), "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;

    private static List<string> GetRows(string html) =>
        [.. Regex.Matches(html, "<span class=\"row-title\">([^<]*)</span>").Select(match => match.Groups[1].Value)];

    private static List<string> GetPlaces(string html) => GetLinks(Regex.Match(html, "(?s)<ul class=\"rows\">.*?</ul>").Value);

    private static List<string> GetPath(string html) => GetLinks(Regex.Match(html, "(?s)<nav class=\"path\".*?</nav>").Value);

    private static List<string> GetLinks(string html) =>
        [.. Regex.Matches(html, "<a [^>]*>(?:<span[^>]*></span>)?([^<]*)</a>").Select(match => match.Groups[1].Value)];
}
