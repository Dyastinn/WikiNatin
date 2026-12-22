using System.Net;
using System.Text.RegularExpressions;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.IntegrationTests.Sections;

public class SidebarTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
    public async Task Space_shows_only_its_top_level()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        await app.CreatePageAsync(space, "Inside", wifi);
        await app.CreatePageAsync(space, "About");
        await app.CreatePageAsync(await app.CreateSpaceAsync("Servers"), "Elsewhere");

        var html = await client.GetStringAsync($"/spaces/{space}");

        Assert.Equal(["Network", "Wi-Fi", "About"], GetTree(html));
        Assert.Equal("Network", GetCurrent(html));
    }

    [Fact]
    public async Task Page_shows_the_open_path_to_it_and_leaves_other_sections_closed()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        var cables = await app.CreateSectionAsync(space, "Cables");
        await app.CreatePageAsync(space, "Hidden", cables);
        await app.CreatePageAsync(space, "Reset", wifi);
        var page = await app.CreatePageAsync(space, "Guest zone", zones);

        var html = await client.GetStringAsync($"/pages/{page}");

        Assert.Equal(["Network", "Wi-Fi", "Zones", "Guest zone", "Reset", "Cables"], GetTree(html));
        Assert.Equal("Guest zone", GetCurrent(html));
        Assert.Equal([$"/sections/tree/{cables}"], GetLoadAddresses(html));
    }

    [Fact]
    public async Task Sections_opened_before_are_still_open_on_another_page()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        await app.CreatePageAsync(space, "Guests", zones);
        var cables = await app.CreateSectionAsync(space, "Cables");
        await app.CreatePageAsync(space, "Colors", cables);
        var page = await app.CreatePageAsync(space, "About");

        // Zones is inside a closed section, so it can't be seen.
        Assert.Equal(["Network", "Wi-Fi", "Cables", "Colors", "About"],
            GetTree(await GetWithOpenAsync($"/pages/{page}", $"{cables}.{zones}")));
        Assert.Equal(["Network", "Wi-Fi", "Zones", "Guests", "Cables", "About"],
            GetTree(await GetWithOpenAsync($"/spaces/{space}", $"{wifi}.{zones}")));
        Assert.Equal(["Network", "Wi-Fi", "Zones", "Cables", "Colors", "About"],
            GetTree(await GetWithOpenAsync($"/sections/{wifi}", $"{cables}")));
    }

    [Fact]
    public async Task Open_sections_of_another_space_or_nonsense_are_ignored()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        await app.CreatePageAsync(space, "Reset", wifi);
        var servers = await app.CreateSpaceAsync("Servers");
        await app.CreatePageAsync(servers, "Secret", await app.CreateSectionAsync(servers, "Racks"));
        var elsewhere = await app.CreateSectionAsync(servers, "Racks 2");
        var tooMany = string.Join('.', Enumerable.Range(1000, 60)) + $".{wifi}";

        foreach (var cookie in new[] { $"{elsewhere}", "-1.abc..99999999999999999999.%27", tooMany })
        {
            Assert.Equal(["Network", "Wi-Fi"], GetTree(await GetWithOpenAsync($"/spaces/{space}", cookie)));
        }
    }

    [Fact]
    public async Task Section_page_shows_the_section_open()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        await app.CreatePageAsync(space, "Reset", wifi);

        var html = await client.GetStringAsync($"/sections/{wifi}");

        Assert.Equal(["Network", "Wi-Fi", "Reset"], GetTree(html));
        Assert.Equal("Wi-Fi", GetCurrent(html));
    }

    [Fact]
    public async Task Opening_a_section_loads_only_what_is_directly_in_it()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        var zones = await app.CreateSectionAsync(space, "Zones", wifi);
        await app.CreatePageAsync(space, "Deep", zones);
        await app.CreatePageAsync(space, "Reset", wifi);
        var deleted = await app.CreatePageAsync(space, "Deleted", wifi);
        await client.SubmitFormAsync($"/pages/delete/{deleted}");

        var html = await client.GetStringAsync($"/sections/tree/{wifi}");

        Assert.StartsWith("<ul>", html.Trim());
        Assert.DoesNotContain("<html", html);
        Assert.Equal(["Zones", "Reset"], GetLinks(html));
        Assert.Equal([$"/sections/tree/{zones}"], GetLoadAddresses(html));
        Assert.Contains("Empty", await client.GetStringAsync($"/sections/tree/{await app.CreateSectionAsync(space, "New")}"));
    }

    [Fact]
    public async Task Long_level_is_cut_off_but_still_shows_the_current_page()
    {
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        long last = 0;
        for (var number = 1; number <= PagedList.PageSize + 2; number++)
        {
            last = await app.CreatePageAsync(space, $"Page {number:000}", wifi);
        }

        var tree = GetTree(await client.GetStringAsync($"/pages/{last}"));
        var section = GetTree(await client.GetStringAsync($"/sections/{wifi}"));
        var loaded = GetLinks(await client.GetStringAsync($"/sections/tree/{wifi}"));

        Assert.Equal(["Page 050", "Page 052", "More…"], tree[^3..]);
        Assert.Equal(["Page 049", "Page 050", "More…"], section[^3..]);
        Assert.Equal(PagedList.PageSize + 1, loaded.Count);
        Assert.Equal("More…", loaded[^1]);
    }

    [Fact]
    public async Task Level_that_exactly_fits_has_no_more_link()
    {
        for (var number = 1; number <= PagedList.PageSize; number++)
        {
            await app.CreatePageAsync(space, $"Page {number:000}");
        }

        Assert.Equal("Page 050", GetTree(await client.GetStringAsync($"/spaces/{space}"))[^1]);
    }

    [Fact]
    public async Task Tree_refuses_what_is_not_an_open_section()
    {
        var page = await app.CreatePageAsync(space, "Reset");
        var wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        await client.SubmitFormAsync($"/spaces/delete/{space}");

        foreach (var id in new[] { page, wifi, 999 })
        {
            Assert.Equal((id, HttpStatusCode.NotFound), (id, (await client.GetAsync($"/sections/tree/{id}")).StatusCode));
        }
    }

    [Fact]
    public async Task Names_are_shown_as_text()
    {
        var parent = await app.CreateSectionAsync(space, "<script>alert(1)</script>");
        await app.CreateSectionAsync(space, "<script>alert(2)</script>", parent);

        foreach (var address in new[] { $"/spaces/{space}", $"/sections/{parent}", $"/sections/tree/{parent}" })
        {
            Assert.DoesNotContain("<script>alert", await client.GetStringAsync(address));
        }
    }

    [Fact]
    public async Task Pages_outside_a_space_have_no_sidebar() =>
        Assert.DoesNotContain("class=\"sidebar\"", await client.GetStringAsync("/"));

    private async Task<string> GetWithOpenAsync(string address, string openSections)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Add("Cookie", $"{app.SignInCookie}; open-sections={openSections}");
        var response = await client.SendAsync(request);
        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
    }

    private static List<string> GetTree(string html) =>
        GetLinks(Regex.Match(html, "(?s)<nav class=\"sidebar\".*?</nav>").Value);

    private static List<string> GetLinks(string html) =>
        [.. Regex.Matches(html, "<a class=\"tree-link[^>]*>(?:<span[^>]*></span>)?([^<]*)</a>")
            .Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))];

    private static string GetCurrent(string html) =>
        Assert.Single(Regex.Matches(html, "aria-current=\"page\"[^>]*>(?:<span[^>]*></span>)?([^<]*)</a>")).Groups[1].Value;

    private static List<string> GetLoadAddresses(string html) =>
        [.. Regex.Matches(html, "hx-get=\"([^\"]*)\"").Select(match => match.Groups[1].Value)];
}
