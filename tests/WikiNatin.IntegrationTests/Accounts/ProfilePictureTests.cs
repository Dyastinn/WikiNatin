using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;

namespace WikiNatin.IntegrationTests.Accounts;

public class ProfilePictureTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly byte[] Png = TestFiles.CreateImage(SKEncodedImageFormat.Png);

    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Picture_shows_wherever_the_person_does()
    {
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");

        var response = await SaveAsync(admin, "me.png", Png);

        Assert.Contains("Profile saved", await response.Content.ReadAsStringAsync());
        var picture = await GetPictureAsync(admin);
        foreach (var address in new[] { "/spaces", $"/pages/{page}", $"/pages/history/{page}", "/users" })
        {
            // Once in the account menu, once on what they wrote or in the list.
            var html = await admin.GetStringAsync(address);
            Assert.Equal((address, 2), (address, Regex.Matches(html, $"<img class=\"avatar [^>]*src=\"{picture}\"").Count));
        }

        Assert.Contains($"src=\"{picture}\"", await admin.GetStringAsync("/roles/1"));
        Assert.DoesNotContain("<img class=\"avatar", await cora.GetStringAsync("/account"));
    }

    [Fact]
    public async Task Everyone_signed_in_can_open_it_and_nobody_else()
    {
        await SaveAsync(cora, "me.png", Png);
        var picture = await GetPictureAsync(cora);

        var response = await admin.GetAsync(picture);
        Assert.Equal("image/webp", response.Content.Headers.ContentType!.MediaType);
        var signedOut = await app.CreateSignedOutClient().GetAsync(picture);
        Assert.Equal("/signin", signedOut.RequestMessage!.RequestUri!.AbsolutePath);

        // A picture that was replaced is no longer for others.
        await SaveAsync(cora, "other.png", Png);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(picture)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(await GetPictureAsync(cora))).StatusCode);
    }

    [Fact]
    public async Task Only_your_own_changes()
    {
        var other = await ReadAsync(db => db.Users.Where(user => user.Name != "Cora").Select(user => user.Id).FirstAsync());

        await cora.UploadAsync($"/account?handler=Profile&id={other}", "me.png", Png, "Profile.Picture",
            ("Profile.Name", "Cora"), ("Profile.Id", $"{other}"), ("UserId", $"{other}"));

        Assert.Equal(["Cora"], await ReadAsync(db => db.Users.Where(user => user.PictureId != null).Select(user => user.Name).ToListAsync()));
    }

    [Fact]
    public async Task Picture_is_made_small_and_stays_until_it_is_removed()
    {
        await SaveAsync(cora, "me.jpg", TestFiles.CreateImage(SKEncodedImageFormat.Jpeg, 2000, 1000));
        var picture = await GetPictureAsync(cora);
        using var saved = SKBitmap.Decode(await cora.GetByteArrayAsync(picture));
        Assert.Equal((400, 200), (saved.Width, saved.Height));

        await cora.SubmitFormAsync("/account?handler=Profile", ("Profile.Name", "Cora B"));
        Assert.Equal(picture, await GetPictureAsync(cora));

        await cora.SubmitFormAsync("/account?handler=Profile", ("Profile.Name", "Cora B"), ("Profile.RemovePicture", "true"));
        Assert.Matches("<span class=\"avatar cover-[1-8]\"[^>]*>C<", await cora.GetStringAsync("/account"));
    }

    [Fact]
    public async Task Who_manages_users_can_remove_it_but_not_choose_another()
    {
        await SaveAsync(cora, "me.png", Png);
        var id = await ReadAsync(db => db.Users.Where(user => user.Name == "Cora").Select(user => user.Id).SingleAsync());
        var email = await ReadAsync(db => db.Users.Where(user => user.Id == id).Select(user => user.Email!).SingleAsync());
        var address = $"/users/edit/{id}";
        var html = await admin.GetStringAsync(address);
        Assert.Contains("name=\"RemovePicture\"", html);
        Assert.DoesNotContain("type=\"file\"", html);

        await admin.SubmitFormAsync(address, ("Form.Name", "Cora"), ("Form.Email", email));
        Assert.Equal(1, await ReadAsync(db => db.Users.CountAsync(user => user.PictureId != null)));

        // Someone who doesn't manage users can't.
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync(address)).StatusCode);

        await admin.SubmitFormAsync(address, ("Form.Name", "Cora"), ("Form.Email", email), ("RemovePicture", "true"));
        Assert.Equal(0, await ReadAsync(db => db.Users.CountAsync(user => user.PictureId != null)));
        Assert.DoesNotContain("name=\"RemovePicture\"", await admin.GetStringAsync(address));
        Assert.Contains("Picture removed", await admin.GetStringAsync("/settings/audit"));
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
            var response = await cora.UploadAsync(
                "/account?handler=Profile", name, content, "Profile.Picture", ("Profile.Name", "Changed"));
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains(message, html);
            Assert.Contains("value=\"Changed\"", html);
        }

        Assert.Equal(0, await ReadAsync(db => db.Files.CountAsync()));
        Assert.Equal(0, await ReadAsync(db => db.Users.CountAsync(user => user.Name == "Changed")));
    }

    [Fact]
    public async Task With_a_temporary_password_nothing_is_stored()
    {
        await ReadAsync(db => db.Users.Where(user => user.Name == "Cora")
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.MustChangePassword, true)));

        await SaveAsync(cora, "me.png", Png);

        Assert.Equal(0, await ReadAsync(db => db.Files.CountAsync()));
    }

    [Fact]
    public async Task Clean_up_deletes_only_pictures_nobody_has()
    {
        await SaveAsync(cora, "old.png", Png);
        var old = await GetPictureAsync(cora);
        await SaveAsync(cora, "now.png", Png);
        await ReadAsync(db => db.Files.ExecuteUpdateAsync(
            set => set.SetProperty(file => file.CreatedAt, DateTimeOffset.UtcNow.AddDays(-8))));

        await using var scope = app.Services.CreateAsyncScope();
        var deleted = await scope.ServiceProvider.GetRequiredService<DeleteUnusedFilesHandler>()
            .HandleAsync(new DeleteUnusedFilesCommand(DateTimeOffset.UtcNow.AddDays(-7)), CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync(old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cora.GetAsync(await GetPictureAsync(cora))).StatusCode);
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, string name, byte[] content) =>
        client.UploadAsync("/account?handler=Profile", name, content, "Profile.Picture", ("Profile.Name", "Cora"));

    // The one in the account menu.
    private static async Task<string> GetPictureAsync(HttpClient client) => Regex.Match(
        await client.GetStringAsync("/account"), "<img class=\"avatar [^>]*src=\"(/files/[0-9]+)\"").Groups[1].Value;

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
