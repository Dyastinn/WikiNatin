using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Export;

// Cora has one role.
//
//   Network
//     Wi-Fi      section
//       Reset    page with an image, an attachment and a link to Router
//     Vault      private section
//       Codes    page
//     Router     page
public class ExportTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;
    private long codes;
    private long router;
    private long image;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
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
        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        reset = await app.CreatePageAsync(space, "Reset", wifi);
        var vault = await app.CreateSectionAsync(space, "Vault");
        codes = await app.CreatePageAsync(space, "Codes", vault);
        router = await app.CreatePageAsync(space, "Router");
        await ReadAsync(db => db.Nodes.Where(node => node.Id == vault)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));
        await admin.UploadAsync($"/files/images?item={reset}", "map.png", TestFiles.CreateImage(SKEncodedImageFormat.Png));
        image = await ReadAsync(db => db.Files.Select(file => file.Id).SingleAsync());
        await admin.UploadAsync($"/pages/attach/{reset}", "my plan.txt", "The plan"u8.ToArray());
        await admin.SubmitFormAsync($"/pages/edit/{reset}", ("Form.Title", "Reset"), ("RevisionNumber", "1"), ("Form.Html",
            $"<p>See <a href=\"/pages/{router}/router\">Router</a> and <a href=\"/pages/{codes}\">this</a></p><img src=\"/files/{image}\" alt=\"Map\">"));
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Space_becomes_a_zip_with_folders_images_and_attachments()
    {
        var files = await ExportAsync(admin, $"space={space}&format=html");

        var attachment = await ReadAsync(db => db.Files.Where(file => file.Name == "my plan.txt").Select(file => file.Id).SingleAsync());
        Assert.Equal(
            new[] { "index.html", "router.html", "vault/codes.html", "wi-fi/reset.html", $"files/{image}-map.png", $"files/{attachment}-my plan.txt" }.Order(),
            files.Keys.Order());
        Assert.Contains("<h1>Reset</h1>", files["wi-fi/reset.html"]);
        Assert.Contains($"src=\"../files/{image}-map.png\"", files["wi-fi/reset.html"]);
        Assert.Contains("href=\"../router.html\"", files["wi-fi/reset.html"]);
        Assert.Contains($"href=\"../files/{attachment}-my%20plan.txt\"", files["wi-fi/reset.html"]);
        Assert.Contains("href=\"wi-fi/reset.html\"", files["index.html"]);
        Assert.Equal("The plan", files[$"files/{attachment}-my plan.txt"]);
    }

    [Fact]
    public async Task Page_can_be_markdown()
    {
        var files = await ExportAsync(admin, $"item={reset}&format=markdown");

        Assert.DoesNotContain("index.md", files.Keys);
        // The other page isn't in the zip, so the link leads to the wiki.
        Assert.StartsWith($"# Reset\n\nSee [Router](http://localhost/pages/{router}/router)", files["reset.md"]);
        Assert.Contains($"![Map](files/{image}-map.png)", files["reset.md"]);
    }

    [Fact]
    public async Task What_someone_cannot_view_is_not_in_it()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);

        var files = await ExportAsync(cora, $"space={space}&format=html");

        Assert.DoesNotContain(files, file => file.Key.Contains("codes") || file.Key.Contains("vault"));
        Assert.DoesNotContain(files.Values, content => content.Contains("Codes") || content.Contains("Vault"));
        Assert.Contains("wi-fi/reset.html", files.Keys);
    }

    [Fact]
    public async Task Hidden_and_missing_places_cannot_be_exported()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        foreach (var address in new[] { $"item={codes}", "item=999", "space=999", "", $"item={reset}&space={space}" })
        {
            Assert.Equal((address, HttpStatusCode.NotFound), (address, (await cora.GetAsync($"/export?{address}")).StatusCode));
            Assert.Equal(
                (address, HttpStatusCode.NotFound), (address, (await cora.GetAsync($"/export?{address}&format=html")).StatusCode));
        }
    }

    [Fact]
    public async Task Pdf_gets_the_texts_in_the_order_of_the_tree()
    {
        var content = await admin.GetFromJsonAsync<JsonElement>($"/export?space={space}&handler=Pdf");

        Assert.Equal("network.pdf", content.GetProperty("fileName").GetString());
        Assert.False(content.GetProperty("isPage").GetBoolean());
        Assert.Equal(
            [("Wi-Fi", 0, false), ("Reset", 1, true), ("Vault", 0, false), ("Codes", 1, true), ("Router", 0, true)],
            content.GetProperty("items").EnumerateArray().Select(item => (
                item.GetProperty("title").GetString()!,
                item.GetProperty("depth").GetInt32(),
                item.GetProperty("html").ValueKind == JsonValueKind.String)));
        var page = content.GetProperty("items")[1];
        Assert.Contains($"src=\"/files/{image}\"", page.GetProperty("html").GetString());
        Assert.Equal("my plan.txt", Assert.Single(page.GetProperty("attachments").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal("PDF", await ReadAsync(db => db.AuditEntries.Where(entry => entry.Action == AuditAction.PagesExported)
            .Select(entry => entry.Details).SingleAsync()));
    }

    [Fact]
    public async Task Pdf_has_nothing_that_someone_cannot_view()
    {
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);

        var response = await cora.GetAsync($"/export?space={space}&handler=Pdf");
        var content = await response.Content.ReadAsStringAsync();

        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Contains("Reset", content);
        Assert.DoesNotContain("Codes", content);
        Assert.DoesNotContain("Vault", content);
        foreach (var address in new[] { $"item={codes}", "item=999", "space=999", "", $"item={reset}&space={space}" })
        {
            Assert.Equal(
                (address, HttpStatusCode.NotFound), (address, (await cora.GetAsync($"/export?{address}&handler=Pdf")).StatusCode));
        }
    }

    [Fact]
    public async Task Too_many_images_for_a_pdf_are_refused()
    {
        await ReadAsync(db => db.Files.Where(file => file.Id == image)
            .ExecuteUpdateAsync(set => set.SetProperty(file => file.Size, 101L * 1024 * 1024)));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await admin.GetAsync($"/export?item={reset}&handler=Pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/export?item={router}&handler=Pdf")).StatusCode);
    }

    [Theory]
    [InlineData("/lib/pdfmake/pdfmake.min.js")]
    [InlineData("/js/export-pdf.js")]
    [InlineData("/fonts/pdf/Inter-Regular.ttf")]
    [InlineData("/fonts/pdf/NotoEmoji.ttf")]
    [InlineData("/icons/octagon-alert.svg")]
    public async Task What_the_browser_needs_for_a_pdf_is_served(string address) =>
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(address)).StatusCode);

    [Fact]
    public async Task Without_a_format_it_asks()
    {
        var html = await admin.GetStringAsync($"/export?item={wifi}");

        Assert.Contains($"/export?item={wifi}&amp;format=markdown", html);
        Assert.Contains($"href=\"/export?item={wifi}\"", await admin.GetStringAsync($"/sections/{wifi}"));
        Assert.Contains($"href=\"/export?item={reset}\"", await admin.GetStringAsync($"/pages/{reset}"));
        Assert.Contains($"href=\"/export?space={space}\"", await admin.GetStringAsync($"/spaces/{space}"));
    }

    [Fact]
    public async Task Too_many_files_are_refused_with_a_reason()
    {
        await ReadAsync(db => db.Files.ExecuteUpdateAsync(set => set.SetProperty(file => file.Size, 1024L * 1024 * 1024)));

        Assert.Contains("too big to export", await admin.GetStringAsync($"/export?space={space}&format=html"));
        Assert.Contains("router.html", (await ExportAsync(admin, $"item={router}&format=html")).Keys);
    }

    private static async Task<Dictionary<string, string>> ExportAsync(HttpClient browser, string query)
    {
        var response = await browser.GetAsync($"/export?{query}");
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        var files = new Dictionary<string, string>();
        foreach (var entry in zip.Entries)
        {
            using var reader = new StreamReader(entry.Open());
            files.Add(entry.FullName, await reader.ReadToEndAsync());
        }

        return files;
    }

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
