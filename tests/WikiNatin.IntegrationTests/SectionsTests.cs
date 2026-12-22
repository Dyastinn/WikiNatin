using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.IntegrationTests;

public class SectionsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;
    private long spaceId;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
        spaceId = await CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Created_section_opens_and_is_listed_in_its_space()
    {
        var response = await client.SubmitFormAsync($"/sections/new/{spaceId}", ("Form.Name", " Wi-Fi "));

        var section = await response.Content.ReadAsStringAsync();
        Assert.Contains(">Wi-Fi</h1>", section);
        Assert.Contains("Nothing here yet", section);
        Assert.Equal(["Network"], GetPath(section));
        Assert.Matches("/wi-fi\">.*Wi-Fi</a>", await client.GetStringAsync($"/spaces/{spaceId}"));
    }

    [Fact]
    public async Task Sections_nest_five_levels_deep_and_show_the_whole_path()
    {
        long? parent = null;
        for (var level = 1; level <= 5; level++)
        {
            var address = $"/sections/new/{spaceId}" + (parent is null ? "" : $"?section={parent}");
            var response = await client.SubmitFormAsync(address, ("Form.Name", $"Level {level}"));
            parent = long.Parse(response.RequestMessage!.RequestUri!.Segments[2].TrimEnd('/'));
        }

        var pageResponse = await client.SubmitFormAsync(
            $"/pages/new/{spaceId}?section={parent}", ("Form.Title", "Reset"), ("Form.Html", "<p>Hi</p>"));

        Assert.Equal(
            ["Network", "Level 1", "Level 2", "Level 3", "Level 4"],
            GetPath(await client.GetStringAsync($"/sections/{parent}")));
        Assert.Equal(
            ["Network", "Level 1", "Level 2", "Level 3", "Level 4", "Level 5"],
            GetPath(await pageResponse.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Section_lists_only_its_direct_children_with_new_ones_at_the_end()
    {
        var wifi = await CreateSectionAsync("Wi-Fi");
        await CreatePageAsync("Access points", wifi);
        var zones = await CreateSectionAsync("Zones", wifi);
        await CreatePageAsync("Deep page", zones);
        await CreatePageAsync("Top page");

        var section = await client.GetStringAsync($"/sections/{wifi}");
        var space = await client.GetStringAsync($"/spaces/{spaceId}");

        Assert.Equal(["Access points", "Zones"], GetRows(section));
        Assert.Equal(["Wi-Fi", "Top page"], GetRows(space));
    }

    [Fact]
    public async Task Long_section_is_split()
    {
        var wifi = await CreateSectionAsync("Wi-Fi");
        for (var number = 1; number <= PagedList.PageSize + 1; number++)
        {
            await CreatePageAsync($"Page {number:000}", wifi);
        }

        Assert.Equal(PagedList.PageSize, GetRows(await client.GetStringAsync($"/sections/{wifi}")).Count);
        Assert.Equal(["Page 051"], GetRows(await client.GetStringAsync($"/sections/{wifi}?p=2")));
    }

    [Fact]
    public async Task Parent_must_be_a_section_in_the_same_space()
    {
        var page = await CreatePageAsync("Reset");
        var elsewhere = await CreateSectionAsync("Racks", inSpace: await CreateSpaceAsync("Servers"));

        foreach (var parent in new[] { page, elsewhere, 999 })
        {
            Assert.Null(await TryCreateSectionAsync("Refused", parent, spaceId));
            Assert.Equal(CreatePageStatus.PlaceNotFound, (await TryCreatePageAsync("Refused", parent)).Status);
            foreach (var kind in new[] { "sections", "pages" })
            {
                var response = await client.GetAsync($"/{kind}/new/{spaceId}?section={parent}");
                Assert.Equal((kind, parent, HttpStatusCode.NotFound), (kind, parent, response.StatusCode));
            }
        }

        Assert.Equal(2, await CountNodesAsync());
    }

    [Fact]
    public async Task Page_addresses_refuse_a_section_and_the_other_way_round()
    {
        var section = await CreateSectionAsync("Wi-Fi");
        var page = await CreatePageAsync("Reset");

        foreach (var address in new[] { "/pages/{0}", "/pages/edit/{0}", "/pages/delete/{0}", "/pages/history/{0}" })
        {
            var response = await client.GetAsync(string.Format(address, section));
            Assert.Equal((address, HttpStatusCode.NotFound), (address, response.StatusCode));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/sections/{page}")).StatusCode);

        // The handlers must refuse it too, because a form can be sent without opening its page.
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        Assert.Null(await services.GetRequiredService<DeletePageHandler>()
            .HandleAsync(new DeletePageCommand(section), CancellationToken.None));
        Assert.Equal(EditPageResult.PageNotFound, await services.GetRequiredService<EditPageHandler>()
            .HandleAsync(new EditPageCommand(section, 1, "Changed", "", null), CancellationToken.None));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/sections/{section}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_a_page_goes_back_to_its_section()
    {
        var wifi = await CreateSectionAsync("Wi-Fi");
        var page = await CreatePageAsync("Reset", wifi);

        var response = await client.SubmitFormAsync($"/pages/delete/{page}");

        Assert.Equal($"/sections/{wifi}", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Empty(GetRows(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Deleting_a_space_deletes_its_sections()
    {
        var wifi = await CreateSectionAsync("Wi-Fi");
        var page = await CreatePageAsync("Reset", wifi);

        await client.SubmitFormAsync($"/spaces/delete/{spaceId}");

        foreach (var address in new[]
        {
            $"/sections/{wifi}", $"/pages/{page}", $"/sections/new/{spaceId}", $"/sections/new/{spaceId}?section={wifi}",
        })
        {
            Assert.Equal((address, HttpStatusCode.NotFound), (address, (await client.GetAsync(address)).StatusCode));
        }

        Assert.Null(await TryCreateSectionAsync("Refused", wifi, spaceId));
    }

    [Fact]
    public async Task Bad_names_are_refused_and_html_is_shown_as_text()
    {
        var address = $"/sections/new/{spaceId}";
        var empty = await client.SubmitFormAsync(address, ("Form.Name", " "));
        var tooLong = await client.SubmitFormAsync(address, ("Form.Name", new string('a', 201)));
        var tampered = await client.SubmitMultipartFormAsync(address, ("Form.Name", "a\0b"));
        Assert.Contains("Enter a name.", await empty.Content.ReadAsStringAsync());
        Assert.Contains("up to 200 characters", await tooLong.Content.ReadAsStringAsync());
        Assert.Contains("This text has a character", await tampered.Content.ReadAsStringAsync());
        Assert.Equal(0, await CountNodesAsync());

        var parent = await CreateSectionAsync("<script>alert(1)</script>");
        var child = await CreateSectionAsync("Child", parent);
        foreach (var page in new[] { $"/spaces/{spaceId}", $"/sections/{parent}", $"/sections/{child}" })
        {
            Assert.DoesNotContain("<script>alert", await client.GetStringAsync(page));
        }
    }

    [Theory]
    [InlineData("/sections/999")]
    [InlineData("/sections/new/999")]
    public async Task Missing_section_or_space_returns_404(string address) =>
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(address)).StatusCode);

    [Fact]
    public async Task Post_without_antiforgery_token_is_refused()
    {
        var form = new FormUrlEncodedContent([KeyValuePair.Create("Form.Name", "Wi-Fi")]);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/sections/new/{spaceId}", form)).StatusCode);
        Assert.Equal(0, await CountNodesAsync());
    }

    private static List<string> GetPath(string html) =>
        GetLinks(Regex.Match(html, "(?s)<nav class=\"path\".*?</nav>").Value);

    private static List<string> GetRows(string html) =>
        [.. Regex.Matches(html, "<span class=\"row-title\">([^<]*)</span>").Select(match => match.Groups[1].Value)];

    // The text of each link, without its icon.
    private static List<string> GetLinks(string html) =>
        [.. Regex.Matches(html, "<a [^>]*>(?:<span[^>]*></span>)?([^<]*)</a>").Select(match => match.Groups[1].Value)];

    private async Task<long> CreateSpaceAsync(string name)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreateSpaceHandler>()
            .HandleAsync(new CreateSpaceCommand(name, null, null), CancellationToken.None);
    }

    private async Task<long> CreateSectionAsync(string name, long? parent = null, long? inSpace = null) =>
        (await TryCreateSectionAsync(name, parent, inSpace ?? spaceId))!.Value;

    private async Task<long?> TryCreateSectionAsync(string name, long? parent, long inSpace)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreateSectionHandler>()
            .HandleAsync(new CreateSectionCommand(inSpace, parent, name, null), CancellationToken.None);
    }

    private async Task<long> CreatePageAsync(string title, long? section = null) =>
        (await TryCreatePageAsync(title, section)).PageId;

    private async Task<CreatePageResult> TryCreatePageAsync(string title, long? section)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreatePageHandler>()
            .HandleAsync(new CreatePageCommand(spaceId, title, "<p>Hi</p>", null, section), CancellationToken.None);
    }

    private async Task<int> CountNodesAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Nodes.CountAsync();
    }
}
