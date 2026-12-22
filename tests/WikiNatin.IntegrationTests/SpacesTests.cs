using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class SpacesTests(PostgresFixture postgres) : IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        client = app.CreateClient();
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Theory]
    [InlineData("a\0b", "")]
    [InlineData("Network", "a\0b")]
    public async Task Null_character_is_refused(string name, string description)
    {
        var response = await client.SubmitMultipartFormAsync(
            "/spaces/new", ("Form.Name", name), ("Form.Description", description));

        Assert.Contains("This text has a character", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Home_page_says_when_there_are_no_spaces() =>
        Assert.Contains("No spaces yet", await client.GetStringAsync("/"));

    [Fact]
    public async Task Created_space_opens_and_is_listed()
    {
        var response = await client.SubmitFormAsync(
            "/spaces/new", ("Form.Name", " Network "), ("Form.Description", "Routers and cables"));

        var page = await response.Content.ReadAsStringAsync();
        var home = await client.GetStringAsync("/");
        Assert.Contains(">Network</h1>", page);
        Assert.Contains("Routers and cables", page);
        Assert.Contains("/network\">Network</a>", home);
        Assert.Contains("Routers and cables", home);
    }

    [Theory]
    [InlineData("/spaces/new")]
    [InlineData("/spaces/edit/{id}")]
    public async Task Only_required_fields_have_a_star(string address)
    {
        var id = await CreateAsync("Network");

        var html = await client.GetStringAsync(address.Replace("{id}", $"{id}"));

        Assert.Contains("Name <span class=\"field-required\" aria-hidden=\"true\">*</span></label>", html);
        Assert.Contains("Description</label>", html);
        Assert.Single(Regex.Matches(html, "aria-required=\"true\""));
    }

    [Theory]
    [InlineData("", "Enter a name.")]
    [InlineData("   ", "Enter a name.")]
    [InlineData(null, "The name can have up to 200 characters.")]
    public async Task Bad_name_is_refused(string? name, string message)
    {
        var response = await client.SubmitFormAsync(
            "/spaces/new", ("Form.Name", name ?? new string('a', 201)), ("Form.Description", "Kept text"));

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains(message, page);
        Assert.Contains("Kept text", page);
        Assert.Empty(await GetSpacesAsync());
    }

    [Fact]
    public async Task Spaces_with_the_same_name_get_different_slugs()
    {
        await CreateAsync("Network");
        await CreateAsync("Network");

        Assert.Equal(["network", "network-2"], (await GetSpacesAsync()).Select(space => space.Slug));
    }

    [Fact]
    public async Task Spaces_created_at_the_same_moment_get_different_slugs()
    {
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CreateAsync("Network")));

        Assert.Equal(5, (await GetSpacesAsync()).Select(space => space.Slug).Distinct().Count());
    }

    [Fact]
    public async Task Name_and_description_with_html_are_shown_as_text()
    {
        var id = await CreateAsync("<script>alert(1)</script>", "<b>bold</b>");

        foreach (var address in new[] { "/", $"/spaces/{id}", $"/spaces/edit/{id}", $"/spaces/delete/{id}" })
        {
            var html = await client.GetStringAsync(address);
            Assert.DoesNotContain("<script>", html);
            Assert.DoesNotContain("<b>", html);
        }
    }

    [Fact]
    public async Task Edited_space_shows_the_changes_and_old_links_still_work()
    {
        var id = await CreateAsync("Network");

        await client.SubmitFormAsync(
            $"/spaces/edit/{id}", ("Form.Name", "Servers"), ("Form.Description", "Racks"));

        var page = await client.GetStringAsync($"/spaces/{id}/network");
        Assert.Contains(">Servers</h1>", page);
        Assert.Contains("Racks", page);
        Assert.Equal("servers", Assert.Single(await GetSpacesAsync()).Slug);
    }

    [Fact]
    public async Task Edit_without_a_name_is_refused()
    {
        var id = await CreateAsync("Network");

        var response = await client.SubmitFormAsync($"/spaces/edit/{id}", ("Form.Name", ""));

        Assert.Contains("Enter a name.", await response.Content.ReadAsStringAsync());
        Assert.Equal("Network", Assert.Single(await GetSpacesAsync()).Name);
    }

    [Fact]
    public async Task Deleted_space_is_gone_everywhere()
    {
        var id = await CreateAsync("Network");

        await client.SubmitFormAsync($"/spaces/delete/{id}");

        Assert.DoesNotContain(">Network</a>", await client.GetStringAsync("/"));
        await AssertNotFoundAsync(id);
    }

    [Fact]
    public async Task Missing_space_returns_404() => await AssertNotFoundAsync(999);

    [Fact]
    public async Task Changes_to_a_space_deleted_meanwhile_return_404()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        var isEdited = await services.GetRequiredService<EditSpaceHandler>()
            .HandleAsync(new EditSpaceCommand(999, "Name", null), CancellationToken.None);
        var isDeleted = await services.GetRequiredService<DeleteSpaceHandler>()
            .HandleAsync(new DeleteSpaceCommand(999), CancellationToken.None);

        Assert.False(isEdited);
        Assert.False(isDeleted);
    }

    [Fact]
    public async Task Post_without_antiforgery_token_is_refused()
    {
        var form = new FormUrlEncodedContent([KeyValuePair.Create("Form.Name", "Network")]);

        var response = await client.PostAsync("/spaces/new", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetSpacesAsync());
    }

    [Fact]
    public async Task Long_list_is_split_into_pages()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
            db.Spaces.AddRange(Enumerable.Range(1, PagedList.PageSize + 1)
                .Select(number => new Space { Name = $"Space {number:000}", Slug = $"space-{number}" }));
            await db.SaveChangesAsync();
        }

        var first = await client.GetStringAsync("/");
        var second = await client.GetStringAsync("/?p=2");

        Assert.Contains(">Space 050</a>", first);
        Assert.DoesNotContain(">Space 051</a>", first);
        Assert.Contains(">Next</a>", first);
        Assert.Contains(">Space 051</a>", second);
        Assert.DoesNotContain(">Next</a>", second);
        Assert.Contains(">Previous</a>", second);
    }

    [Theory]
    [InlineData("/?p=-1")]
    [InlineData("/?p=2147483647")]
    [InlineData("/?p=abc")]
    public async Task Odd_page_number_gives_no_error(string address) =>
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(address)).StatusCode);

    [Fact]
    public async Task Card_shows_when_a_page_in_the_space_was_last_saved()
    {
        var network = await CreateAsync("Network");
        await CreateAsync("Servers");
        var old = await app.CreatePageAsync(network, "Old");
        var newest = await app.CreatePageAsync(network, "Newest", await app.CreateSectionAsync(network, "Wi-Fi"));
        await SetSavedAtAsync(old, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        await SetSavedAtAsync(newest, new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var home = await client.GetStringAsync("/");
        Assert.Contains("datetime=\"2021-01-01", home);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(home, "<time"));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(home, "No pages yet"));

        await client.SubmitFormAsync($"/pages/delete/{newest}");
        Assert.Contains("datetime=\"2020-01-01", await client.GetStringAsync("/"));
    }

    private async Task SetSavedAtAsync(long page, DateTime time)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WikiDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE page_revisions SET created_at = {time} WHERE node_id = {page}");
    }

    private async Task<long> CreateAsync(string name, string? description = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreateSpaceHandler>()
            .HandleAsync(new CreateSpaceCommand(name, description), CancellationToken.None);
    }

    private async Task<List<Space>> GetSpacesAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WikiDbContext>()
            .Spaces.AsNoTracking().OrderBy(space => space.Id).ToListAsync();
    }

    private async Task AssertNotFoundAsync(long id)
    {
        foreach (var address in new[] { $"/spaces/{id}", $"/spaces/edit/{id}", $"/spaces/delete/{id}" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(address)).StatusCode);
        }
    }
}
