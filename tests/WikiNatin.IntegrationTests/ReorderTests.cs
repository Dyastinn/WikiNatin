using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class ReorderTests(PostgresFixture postgres) : IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long space;

    // A page, a section and a page, in that order.
    private long intro;
    private long wifi;
    private long faq;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        space = await app.CreateSpaceAsync("Network");
        intro = await app.CreatePageAsync(space, "Intro");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        faq = await app.CreatePageAsync(space, "FAQ");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Theory]
    [InlineData("Intro", ReorderTo.Up, null, "Intro Wi-Fi FAQ")]
    [InlineData("Intro", ReorderTo.Down, null, "Wi-Fi Intro FAQ")]
    [InlineData("FAQ", ReorderTo.Up, null, "Intro FAQ Wi-Fi")]
    [InlineData("FAQ", ReorderTo.Down, null, "Intro Wi-Fi FAQ")]
    [InlineData("Intro", ReorderTo.Below, "FAQ", "Wi-Fi FAQ Intro")]
    [InlineData("Intro", ReorderTo.Above, "FAQ", "Wi-Fi Intro FAQ")]
    [InlineData("FAQ", ReorderTo.Above, "Intro", "FAQ Intro Wi-Fi")]
    [InlineData("FAQ", ReorderTo.Below, "Intro", "Intro FAQ Wi-Fi")]
    [InlineData("Wi-Fi", ReorderTo.Below, "Intro", "Intro Wi-Fi FAQ")]
    [InlineData("Wi-Fi", ReorderTo.Above, "Wi-Fi", "Intro Wi-Fi FAQ")]
    public async Task Item_moves_to_its_new_place(string item, ReorderTo to, string? neighbor, string expected)
    {
        var ids = new Dictionary<string, long> { ["Intro"] = intro, ["Wi-Fi"] = wifi, ["FAQ"] = faq };

        var result = await ReorderAsync(ids[item], to, neighbor is null ? null : ids[neighbor]);

        Assert.Equal(expected, string.Join(' ', await GetRowsAsync()));
        Assert.Equal(expected != "Intro Wi-Fi FAQ", result!.IsChanged);
    }

    [Fact]
    public async Task Form_saves_the_order_and_shows_the_list_and_tree_again()
    {
        var response = await SubmitAsync(faq, ("To", "Above"), ("NeighborId", $"{intro}"));

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal($"/spaces/{space}", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal(["FAQ", "Intro", "Wi-Fi"], GetRows(html));
        Assert.Contains("Order saved", html);
        Assert.Matches("(?s)id=\"tree\".*FAQ.*Intro.*Wi-Fi.*id=\"contents\"", html);
    }

    // So nobody drags something by accident while reading.
    [Fact]
    public async Task Tools_to_change_the_order_only_show_while_arranging()
    {
        foreach (var address in new[] { $"/spaces/{space}", $"/sections/{wifi}" })
        {
            await app.CreatePageAsync(space, "One", wifi);
            await app.CreatePageAsync(space, "Two", wifi);
            var reading = await client.GetStringAsync(address);
            var arranging = await client.GetStringAsync($"{address}?arrange=true");

            foreach (var tool in new[] { "data-grip", "/sections/reorder/", "below=", "reorder.js" })
            {
                Assert.DoesNotContain(tool, reading);
                Assert.Contains(tool, arranging);
            }

            Assert.Contains($"href=\"{address}?arrange=true\"", reading);
            Assert.Contains($"href=\"{address}\"><span class=\"icon icon-check\"", Regex.Replace(arranging, " class=\"button[^\"]*\"", ""));
            Assert.Contains("New page", reading);
            Assert.Contains("New section", reading);
        }
    }

    [Fact]
    public async Task Nothing_to_arrange_without_two_items()
    {
        await app.CreatePageAsync(space, "Alone", wifi);

        Assert.DoesNotContain("arrange=true", await client.GetStringAsync($"/sections/{wifi}"));
    }

    [Fact]
    public async Task Only_the_same_section_changes()
    {
        var one = await app.CreatePageAsync(space, "One", wifi);
        var two = await app.CreatePageAsync(space, "Two", wifi);

        await ReorderAsync(two, ReorderTo.Up);
        var elsewhere = await ReorderAsync(two, ReorderTo.Below, faq);

        Assert.False(elsewhere!.IsChanged);
        Assert.Equal(["Two", "One"], GetRows(await client.GetStringAsync($"/sections/{wifi}")));
        Assert.Equal(["Intro", "Wi-Fi", "FAQ"], await GetRowsAsync());
        var response = await SubmitAsync(one, ("To", "Up"), from: $"/sections/{wifi}?arrange=true");
        Assert.Equal($"/sections/{wifi}", response.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task New_items_go_to_the_end_or_below_the_chosen_one()
    {
        await client.SubmitFormAsync($"/pages/new/{space}?below={intro}", ("Form.Title", "Second"));
        await client.SubmitFormAsync($"/sections/new/{space}?below={intro}", ("Form.Name", "Third"));
        await client.SubmitFormAsync($"/pages/new/{space}", ("Form.Title", "Last"));
        await client.SubmitFormAsync($"/pages/new/{space}?below={faq}", ("Form.Title", "After FAQ"));

        Assert.Equal(["Intro", "Third", "Second", "Wi-Fi", "FAQ", "After FAQ", "Last"], await GetRowsAsync());
    }

    [Fact]
    public async Task New_item_below_one_that_is_gone_or_elsewhere_goes_to_the_end()
    {
        var inside = await app.CreatePageAsync(space, "Inside", wifi);
        await client.SubmitFormAsync($"/pages/delete/{intro}");

        await client.SubmitFormAsync($"/pages/new/{space}?below={intro}", ("Form.Title", "A"));
        await client.SubmitFormAsync($"/pages/new/{space}?below={inside}", ("Form.Title", "B"));

        Assert.Equal(["Wi-Fi", "FAQ", "A", "B"], await GetRowsAsync());
    }

    [Fact]
    public async Task Item_can_move_across_the_pages_of_a_long_list()
    {
        for (var number = 4; number <= PagedList.PageSize + 1; number++)
        {
            await app.CreatePageAsync(space, $"Page {number}");
        }

        var second = $"/spaces/{space}?p=2&arrange=true";
        Assert.Equal(["Page 51"], GetRows(await client.GetStringAsync(second)));
        Assert.Contains("?p=1&amp;arrange=true\"", await client.GetStringAsync(second));
        var last = long.Parse(Regex.Match(await client.GetStringAsync(second), "data-item=\"(\\d+)\"").Groups[1].Value);
        var response = await SubmitAsync(last, ("To", "Up"), from: second, listPage: 2);

        Assert.Equal("?p=2&arrange=true", response.RequestMessage!.RequestUri!.Query);
        Assert.Equal(["Page 50"], GetRows(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Moves_at_the_same_moment_keep_every_item_once()
    {
        await Task.WhenAll(Enumerable.Range(0, 12).Select(number => number % 3 == 2
            ? app.CreatePageAsync(space, $"New {number}")
            : (Task)ReorderAsync(number % 2 == 0 ? intro : faq, number % 2 == 0 ? ReorderTo.Down : ReorderTo.Up)));

        var rows = await GetRowsAsync();
        Assert.Equal(7, rows.Count);
        Assert.Equal(7, rows.Distinct().Count());
    }

    [Fact]
    public async Task Missing_items_and_wrong_requests_are_refused()
    {
        await client.SubmitFormAsync($"/pages/delete/{faq}");

        Assert.Null(await ReorderAsync(faq, ReorderTo.Up));
        Assert.Null(await ReorderAsync(999, ReorderTo.Up));
        Assert.False((await ReorderAsync(intro, ReorderTo.Below, faq))!.IsChanged);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/sections/reorder/{intro}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(intro, ("To", "Sideways"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(intro, ("To", "7"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(wifi, ("NeighborId", "1"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(
            $"/sections/reorder/{intro}", new FormUrlEncodedContent([KeyValuePair.Create("To", "Down")]))).StatusCode);
        Assert.Equal(["Intro", "Wi-Fi"], await GetRowsAsync());
    }

    private async Task<ReorderedItem?> ReorderAsync(long id, ReorderTo to, long? neighbor = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ReorderItemHandler>()
            .HandleAsync(new ReorderItemCommand(id, to, neighbor), CancellationToken.None);
    }

    // Sends the form of a row, which is on the page of the space or section.
    private async Task<HttpResponseMessage> SubmitAsync(
        long id, (string, string) field, (string, string)? second = null, string? from = null, int listPage = 1)
    {
        var html = await client.GetStringAsync(from ?? $"/spaces/{space}?arrange=true");
        Assert.Contains($"/sections/reorder/{id}?p={listPage}\"", html);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        var fields = new List<(string Name, string Value)> { field, ("__RequestVerificationToken", token) };
        if (second is not null)
        {
            fields.Add(second.Value);
        }

        return await client.PostAsync($"/sections/reorder/{id}?p={listPage}", new FormUrlEncodedContent(
            fields.Select(item => KeyValuePair.Create(item.Name, item.Value))));
    }

    private async Task<List<string>> GetRowsAsync() => GetRows(await client.GetStringAsync($"/spaces/{space}"));

    private static List<string> GetRows(string html) =>
        [.. Regex.Matches(html, "<span class=\"row-title\">([^<]*)</span>").Select(match => match.Groups[1].Value)];
}
