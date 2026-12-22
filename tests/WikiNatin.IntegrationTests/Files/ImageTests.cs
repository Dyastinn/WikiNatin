using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Files;

// Images in the text of a page.
public class ImageTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly byte[] Png = TestFiles.CreateImage(SKEncodedImageFormat.Png);

    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        reset = await app.CreatePageAsync(space, "Reset", wifi);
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
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Image_shows_in_the_page_and_only_to_who_can_view_it()
    {
        var image = await AddImageAsync(admin, $"item={reset}");
        await SavePageAsync(admin, reset, 1, $"<p>Look</p><img src=\"{image}\" alt=\"The router\">");

        var html = await admin.GetStringAsync($"/pages/{reset}");
        Assert.Contains($"<img src=\"{image}\" alt=\"The router\">", html);
        Assert.DoesNotContain("Attachments", html);
        Assert.Contains("The router", await ReadAsync(db => db.PageRevisions.Where(revision => revision.Number == 2).Select(revision => revision.PlainText).SingleAsync()));
        Assert.Equal("image/png", (await admin.GetAsync(image)).Content.Headers.ContentType!.MediaType);

        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(image)).StatusCode);
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(image)).StatusCode);
    }

    [Fact]
    public async Task New_page_keeps_its_images()
    {
        foreach (var (place, address) in new[] { ($"space={space}", $"/pages/new/{space}"), ($"space={space}&section={wifi}", $"/pages/new/{space}?section={wifi}") })
        {
            var image = await AddImageAsync(admin, place);
            Assert.Contains($"/files/images?{place}\"", WebUtility.HtmlDecode(await admin.GetStringAsync(address)));

            var response = await admin.SubmitFormAsync(address, ("Form.Title", "New"), ("Form.Html", $"<img src=\"{image}\" alt=\"\">"));

            Assert.Contains($"<img src=\"{image}\"", await response.Content.ReadAsStringAsync());
            await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
            Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(image)).StatusCode);
        }
    }

    [Fact]
    public async Task Until_it_is_saved_only_the_writer_sees_an_image()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        var image = await AddImageAsync(cora, $"item={reset}");

        // Not even an Admin.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(image)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(image)).StatusCode);

        await SavePageAsync(cora, reset, 1, $"<img src=\"{image}\">");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(image)).StatusCode);

        // Now it belongs to the page, so it closes with it.
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.None);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(image)).StatusCode);
    }

    [Fact]
    public async Task Hidden_image_can_not_be_opened_by_writing_its_address_in_a_page()
    {
        var secretSpace = await app.CreateSpaceAsync("Payroll");
        var salaries = await app.CreatePageAsync(secretSpace, "Salaries");
        var secret = await AddImageAsync(admin, $"item={salaries}");
        await SavePageAsync(admin, salaries, 1, $"<img src=\"{secret}\">");
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);

        // Left out at once, so it isn't there either when an Admin saves the page later.
        await SavePageAsync(cora, reset, 1, $"<p>Hi</p><img src=\"{secret}\">");
        Assert.DoesNotContain(secret, await admin.GetStringAsync($"/pages/{reset}"));
        await SavePageAsync(admin, reset, 2, "<p>Hi</p>");
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(secret)).StatusCode);

        // Someone who can open it may put it on another page.
        await SavePageAsync(admin, reset, 3, $"<img src=\"{secret}\">");
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(secret)).StatusCode);
    }

    [Fact]
    public async Task Older_version_still_shows_a_removed_image_but_a_copy_does_not_get_it()
    {
        var old = await AddImageAsync(admin, $"item={reset}");
        var now = await AddImageAsync(admin, $"item={reset}");
        await SavePageAsync(admin, reset, 1, $"<img src=\"{old}\">");
        await SavePageAsync(admin, reset, 2, $"<img src=\"{now}\">");
        Assert.Contains(old, await admin.GetStringAsync($"/pages/history/{reset}/2"));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(old)).StatusCode);

        var other = await app.CreateSpaceAsync("Office");
        await app.GiveAsync(role, AccessPlace.ForSpace(other), AccessLevel.View);
        await admin.SubmitFormAsync($"/sections/copy/{reset}?space={other}", ("Form.Name", "Reset"));

        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(now)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(old)).StatusCode);

        // Restoring brings it back.
        await admin.SubmitFormAsync($"/pages/history/{reset}/2", ("NewestNumber", "3"));
        Assert.Contains($"<img src=\"{old}\"", await admin.GetStringAsync($"/pages/{reset}"));
    }

    [Fact]
    public async Task Image_in_the_text_can_not_be_deleted_as_an_attachment()
    {
        var image = await AddImageAsync(admin, $"item={reset}");
        await SavePageAsync(admin, reset, 1, $"<img src=\"{image}\">");

        var address = $"/pages/files/delete/{reset}/{image.Split('/')[^1]}";
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PostAsync(address, new FormUrlEncodedContent(await admin.AddTokenAsync("/password", [])))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(image)).StatusCode);
    }

    [Fact]
    public async Task Only_real_images_are_taken()
    {
        foreach (var (name, content, message) in new[]
        {
            ("plan.pdf", "%PDF-1.7"u8.ToArray(), "Only pictures"),
            ("x.svg", "<svg/>"u8.ToArray(), "Only pictures"),
            ("x.png", "<script>alert(1)</script>"u8.ToArray(), "isn’t what its name says"),
            ("x.png", [], "empty"),
            ("x.png", new byte[2 * 1024 * 1024 + 1], "bigger than 2 MB"),
        })
        {
            var response = await admin.UploadAsync($"/files/images?item={reset}", name, content);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(message, await ReadJsonAsync(response, "error"));
        }

        Assert.Equal(0, await ReadAsync(db => db.Files.CountAsync()));
    }

    [Fact]
    public async Task Only_who_can_edit_there_adds_images()
    {
        string[] places = [$"item={reset}", $"space={space}", $"space={space}&section={wifi}"];
        await ExpectAsync(HttpStatusCode.NotFound);
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        await ExpectAsync(HttpStatusCode.Forbidden);
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        await ExpectAsync(HttpStatusCode.OK);

        foreach (var (place, status) in new[]
        {
            ("", HttpStatusCode.BadRequest),
            ("item=999", HttpStatusCode.NotFound),
            ($"item={wifi}", HttpStatusCode.NotFound),
            ($"space={space}&section={reset}", HttpStatusCode.NotFound),
        })
        {
            Assert.Equal((place, status), (place, (await admin.UploadAsync($"/files/images?{place}", "x.png", Png)).StatusCode));
        }

        async Task ExpectAsync(HttpStatusCode status)
        {
            foreach (var place in places)
            {
                Assert.Equal((place, status), (place, (await cora.UploadAsync($"/files/images?{place}", "x.png", Png)).StatusCode));
            }
        }
    }

    private static async Task<string> AddImageAsync(HttpClient client, string place)
    {
        var address = await ReadJsonAsync(await client.UploadAsync($"/files/images?{place}", "image.png", Png), "url");
        Assert.Matches("^/files/[0-9]+$", address);
        return address;
    }

    private static async Task<string> ReadJsonAsync(HttpResponseMessage response, string name) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(name).GetString()!;

    private static async Task SavePageAsync(HttpClient client, long page, int revision, string html)
    {
        var response = await client.SubmitFormAsync(
            $"/pages/edit/{page}", ("Form.Title", "Reset"), ("Form.Html", html), ("RevisionNumber", $"{revision}"));
        Assert.Contains("Page saved", await response.Content.ReadAsStringAsync());
    }

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
