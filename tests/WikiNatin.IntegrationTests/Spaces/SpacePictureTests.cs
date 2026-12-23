using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Spaces;

public class SpacePictureTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly byte[] Png = TestFiles.CreateImage(SKEncodedImageFormat.Png);

    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        space = await app.CreateSpaceAsync("Network");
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
    public async Task Picture_shows_on_the_card_and_only_to_who_can_view_the_space()
    {
        await SaveAsync(admin, "photo.png", Png);

        var picture = await GetPictureAsync();
        Assert.Contains($"src=\"{picture}\"", await admin.GetStringAsync($"/spaces/edit/{space}"));
        Assert.Equal("image/webp", (await admin.GetAsync(picture)).Content.Headers.ContentType!.MediaType);

        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(picture)).StatusCode);
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(picture)).StatusCode);
        Assert.Contains(picture, await cora.GetStringAsync("/spaces"));

        await admin.SubmitFormAsync($"/spaces/delete/{space}");
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(picture)).StatusCode);
    }

    [Fact]
    public async Task New_space_can_have_a_picture()
    {
        var response = await admin.UploadAsync(
            "/spaces/new", "photo.png", Png, "Form.Picture", ("Form.Name", "Office"));

        Assert.Contains("Space created", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await ReadAsync(db => db.Spaces.CountAsync(item => item.Name == "Office" && item.PictureId != null)));
    }

    [Fact]
    public async Task Large_picture_is_made_small()
    {
        await SaveAsync(admin, "photo.jpg", TestFiles.CreateImage(SKEncodedImageFormat.Jpeg, 3000, 1500));

        using var saved = SKBitmap.Decode(await admin.GetByteArrayAsync(await GetPictureAsync()));
        Assert.Equal((1200, 600), (saved.Width, saved.Height));
    }

    [Fact]
    public async Task Picture_stays_until_it_is_replaced_or_removed()
    {
        await SaveAsync(admin, "photo.png", Png);
        var first = await GetPictureAsync();
        await admin.SubmitFormAsync($"/spaces/edit/{space}", ("Form.Name", "Renamed"));
        Assert.Equal(first, await GetPictureAsync());

        await SaveAsync(admin, "other.png", Png);
        var second = await GetPictureAsync();
        Assert.NotEqual(first, second);

        await admin.SubmitFormAsync($"/spaces/edit/{space}", ("Form.Name", "Network"), ("Form.RemovePicture", "true"));
        Assert.Contains("card-cover", await admin.GetStringAsync("/spaces"));
        Assert.DoesNotContain("card-picture", await admin.GetStringAsync("/spaces"));
    }

    [Fact]
    public async Task Clean_up_deletes_only_pictures_no_space_has()
    {
        await SaveAsync(admin, "old.png", Png);
        var old = await GetPictureAsync();
        await SaveAsync(admin, "now.png", Png);
        var now = await GetPictureAsync();
        await ReadAsync(db => db.Files.ExecuteUpdateAsync(
            set => set.SetProperty(file => file.CreatedAt, DateTimeOffset.UtcNow.AddDays(-8))));

        await using var scope = app.Services.CreateAsyncScope();
        var deleted = await scope.ServiceProvider.GetRequiredService<DeleteUnusedFilesHandler>()
            .HandleAsync(new DeleteUnusedFilesCommand(DateTimeOffset.UtcNow.AddDays(-7)), CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(now)).StatusCode);
    }

    [Fact]
    public async Task Only_real_pictures_are_taken_and_nothing_else_is_saved_then()
    {
        foreach (var (name, content, message) in new[]
        {
            ("plan.pdf", "%PDF-1.7"u8.ToArray(), "Only pictures"),
            ("x.png", "<script>alert(1)</script>"u8.ToArray(), "isn’t what its name says"),
            ("x.png", new byte[2 * 1024 * 1024 + 1], "bigger than 2 MB"),
        })
        {
            foreach (var address in new[] { $"/spaces/edit/{space}", "/spaces/new" })
            {
                var response = await admin.UploadAsync(address, name, content, "Form.Picture", ("Form.Name", "Changed"));
                var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
                Assert.Contains(message, html);
                Assert.Contains("value=\"Changed\"", html);
            }
        }

        Assert.Equal(0, await ReadAsync(db => db.Files.CountAsync()));
        Assert.Equal("Network", await ReadAsync(db => db.Spaces.Select(item => item.Name).SingleAsync()));
    }

    [Fact]
    public async Task Without_edit_nothing_is_stored()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(cora, "x.png", Png)).StatusCode);
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(cora, "x.png", Png)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await cora.UploadAsync("/spaces/new", "x.png", Png, "Form.Picture", ("Form.Name", "Mine"))).StatusCode);

        Assert.Equal(0, await ReadAsync(db => db.Files.CountAsync()));
    }

    private Task<HttpResponseMessage> SaveAsync(HttpClient client, string name, byte[] content) =>
        client.UploadAsync($"/spaces/edit/{space}", name, content, "Form.Picture", ("Form.Name", "Network"));

    private async Task<string> GetPictureAsync() => Regex.Match(
        await admin.GetStringAsync("/spaces"), "<img class=\"card-picture [^>]* src=\"(/files/[0-9]+)\"").Groups[1].Value;

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
