using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Templates;

public class TemplatesTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Page_becomes_a_template_that_a_new_page_starts_with()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var space = await app.CreateSpaceAsync("Network");
        var page = await app.CreatePageAsync(space, "Guide");
        await client.SubmitFormAsync($"/pages/edit/{page}",
            ("Form.Title", "Guide"), ("Form.Html", "<h2>Steps to follow</h2>"), ("RevisionNumber", "1"));
        Assert.DoesNotContain("data-template-choice", await client.GetStringAsync($"/pages/new/{space}"));

        var saved = await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", " How-to "));

        Assert.Equal("/settings/templates", saved.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("How-to", await saved.Content.ReadAsStringAsync());
        var empty = await client.GetStringAsync($"/pages/new/{space}");
        Assert.Contains("How-to</a>", empty);
        Assert.DoesNotContain("Steps to follow", empty);
        var template = await ReadAsync(app, db => db.PageTemplates.SingleAsync());
        Assert.Equal("How-to", template.Name);
        Assert.Contains("Steps to follow", await client.GetStringAsync($"/pages/new/{space}?template={template.Id}"));
    }

    [Fact]
    public async Task Same_name_replaces_the_text()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Guide");
        await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "How-to"));
        await client.SubmitFormAsync($"/pages/edit/{page}",
            ("Form.Title", "Guide"), ("Form.Html", "<p>Newer</p>"), ("RevisionNumber", "1"));

        await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "How-to"));

        Assert.Equal("<p>Newer</p>", (await ReadAsync(app, db => db.PageTemplates.SingleAsync())).Html);
    }

    [Fact]
    public async Task Images_are_left_out()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Guide");
        await client.UploadAsync($"/files/add?item={page}", "map.png", TestFiles.CreateImage(SkiaSharp.SKEncodedImageFormat.Png));
        var image = await ReadAsync(app, db => db.Files.Select(file => file.Id).SingleOrDefaultAsync());
        await client.SubmitFormAsync($"/pages/edit/{page}",
            ("Form.Title", "Guide"), ("Form.Html", $"<p>Map</p><img src=\"/files/{image}\">"), ("RevisionNumber", "1"));

        await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "How-to"));

        Assert.NotEqual(0, image);
        Assert.Equal("<p>Map</p>", (await ReadAsync(app, db => db.PageTemplates.SingleAsync())).Html);
    }

    [Fact]
    public async Task Templates_are_below_the_tags_of_a_new_page_and_not_on_the_edit_page()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var space = await app.CreateSpaceAsync("Network");
        var page = await app.CreatePageAsync(space, "Guide");
        await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "How-to"));

        var html = await client.GetStringAsync($"/pages/new/{space}");

        Assert.True(html.IndexOf("data-template-choice", StringComparison.Ordinal) > html.IndexOf("id=\"tag-input\"", StringComparison.Ordinal));
        Assert.DoesNotContain("data-template-choice", await client.GetStringAsync($"/pages/edit/{page}"));
    }

    [Fact]
    public async Task Draft_is_not_replaced_by_a_template()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var space = await app.CreateSpaceAsync("Network");
        await client.SubmitFormAsync($"/templates/new/{await app.CreatePageAsync(space, "Guide")}", ("Form.Name", "How-to"));
        var template = await ReadAsync(app, db => db.PageTemplates.SingleAsync());
        await client.PostAsync($"/pages/new/{space}?handler=Draft", new FormUrlEncodedContent(
            await client.AddTokenAsync($"/pages/new/{space}", [("Form.Title", ""), ("Form.Html", "<p>My own words</p>")])));

        var html = await client.GetStringAsync($"/pages/new/{space}?template={template.Id}");

        Assert.Contains("My own words", html);
        Assert.DoesNotContain("data-template-choice", html);
    }

    [Fact]
    public async Task Bad_names_and_missing_pages_save_nothing()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Guide");

        var noName = await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", " "));
        var longName = await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", new string('a', 101)));

        Assert.Contains("Give the template a name.", await noName.Content.ReadAsStringAsync());
        Assert.Contains("Use at most 100 characters.", await longName.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/templates/new/999")).StatusCode);
        Assert.Equal(0, await ReadAsync(app, db => db.PageTemplates.CountAsync()));
    }

    [Fact]
    public async Task There_is_a_limit_but_existing_ones_can_still_change()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Guide");
        await ReadAsync(app, async db =>
        {
            db.PageTemplates.AddRange(Enumerable.Range(1, 50).Select(number =>
                new PageTemplate { Name = $"Template {number}", Html = "", UpdatedAt = DateTimeOffset.UtcNow }));
            return await db.SaveChangesAsync();
        });

        var refused = await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "One more"));
        await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "Template 7"));

        Assert.Contains("There are already 50 templates.", await refused.Content.ReadAsStringAsync());
        Assert.Equal("<p>Hi</p>", (await ReadAsync(app, db => db.PageTemplates.SingleAsync(item => item.Name == "Template 7"))).Html);
    }

    [Fact]
    public async Task Template_can_be_deleted()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Guide");
        await client.SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "How-to"));
        var id = (await ReadAsync(app, db => db.PageTemplates.SingleAsync())).Id;

        var deleted = await client.SubmitFormAsync($"/settings/templates?id={id}");

        Assert.Contains("There are no templates yet.", await deleted.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.SubmitFormAsync($"/settings/templates?id={id}")).StatusCode);
    }

    [Fact]
    public async Task Only_an_admin_makes_and_deletes_templates()
    {
        await using var app = await postgres.StartAppAsync();
        var space = await app.CreateSpaceAsync("Network");
        var page = await app.CreatePageAsync(space, "Guide");
        await app.CreateClient().SubmitFormAsync($"/templates/new/{page}", ("Form.Name", "How-to"));
        var id = (await ReadAsync(app, db => db.PageTemplates.SingleAsync())).Id;
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora", allSpaces: AccessLevel.Manage));

        foreach (var address in new[] { $"/templates/new/{page}", "/settings/templates", $"/settings/templates?id={id}" })
        {
            var form = new FormUrlEncodedContent(await cora.AddTokenAsync("/account", [("Form.Name", "Mine")]));
            Assert.Equal((address, HttpStatusCode.Forbidden), (address, (await cora.GetAsync(address)).StatusCode));
            Assert.Equal((address, HttpStatusCode.Forbidden), (address, (await cora.PostAsync(address, form)).StatusCode));
        }

        Assert.DoesNotContain("Save as template", await cora.GetStringAsync($"/pages/{page}"));
        Assert.Contains("How-to</a>", await cora.GetStringAsync($"/pages/new/{space}")); // But they can use them.
        Assert.Equal("How-to", (await ReadAsync(app, db => db.PageTemplates.SingleAsync())).Name);
    }

    private static async Task<T> ReadAsync<T>(TestApp app, Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
